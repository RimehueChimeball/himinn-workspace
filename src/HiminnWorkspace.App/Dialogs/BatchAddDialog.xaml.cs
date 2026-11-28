using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Shell;
using System.Windows.Threading;
using HiminnWorkspace.App.Services;
using Microsoft.Win32;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>扫描结果项。</summary>
public sealed class FileScanItem : INotifyPropertyChanged
{
    public string FullPath { get; init; } = string.Empty;
    public string Directory { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;

    /// <summary>所属子文件夹标签（相对根目录；根目录为空）。</summary>
    public string DirectoryLabel => string.IsNullOrEmpty(Directory)
        ? string.Empty
        : Directory.Replace('\\', '/') + "/";

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>扫描结果分组：同一父目录一个卡片（可折叠）。</summary>
public sealed class ScanGroupViewModel : INotifyPropertyChanged
{
    public string Directory { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;

    public ObservableCollection<FileScanItem> Files { get; } = new();

    private bool _isExpanded = true;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value)
            {
                return;
            }

            _isExpanded = value;
            Notify(nameof(IsExpanded));
            Notify(nameof(FilesVisibility));
            Notify(nameof(Arrow));
            Notify(nameof(ExpandTip));
        }
    }

    /// <summary>组内文件列表可见性（折叠时隐藏）。</summary>
    public Visibility FilesVisibility => _isExpanded ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>折叠箭头：展开时向下，折叠时向右。</summary>
    public string Arrow => _isExpanded ? "\uE70D" : "\uE76C";

    /// <summary>折叠按钮提示文字。</summary>
    public string ExpandTip => Loc(_isExpanded ? "Batch_Collapse" : "Batch_Expand");

    public string CountText => string.Format(Loc("Batch_GroupCount"), Files.Count);

    public ScanGroupViewModel()
    {
        Files.CollectionChanged += (_, _) => Notify(nameof(CountText));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;
}

/// <summary>
/// 批量添加实例对话框：扫描文件夹并按后缀列出文件（按父目录分组、可折叠、边扫描边显示），勾选后添加。
/// </summary>
public partial class BatchAddDialog : Window
{
    private readonly ObservableCollection<ScanGroupViewModel> _groups = new();
    private readonly Dictionary<string, ScanGroupViewModel> _groupIndex = new(StringComparer.OrdinalIgnoreCase);
    private ConcurrentQueue<(string FullPath, string GroupDir)> _scanQueue = new();
    private readonly DispatcherTimer _drainTimer;
    private CancellationTokenSource? _scanCts;
    private int _scanGeneration;

    public BatchAddDialog()
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        GroupList.ItemsSource = _groups;
        _drainTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _drainTimer.Tick += (_, _) => DrainPending();
    }

    public List<string> ResultFiles { get; private set; } = new();

    public string? ResultRunner => string.IsNullOrWhiteSpace(RunnerBox.Text) ? null : RunnerBox.Text.Trim();

    /// <summary>清单导入结果（设置页据此导入）。</summary>
    public List<ListEntry>? ResultImports { get; private set; }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "选择文件夹" };
        if (dialog.ShowDialog(this) == true)
        {
            FolderBox.Text = dialog.FolderName;
        }
    }

    private void BrowseRunner_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择执行程序",
            Filter = "程序 (*.exe)|*.exe|所有文件 (*.*)|*.*",
        };

        if (dialog.ShowDialog(this) == true)
        {
            RunnerBox.Text = dialog.FileName;
        }
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        var folder = FolderBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return;
        }

        var suffix = SuffixBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(suffix) || suffix == "*")
        {
            suffix = "*";
        }
        else
        {
            if (!suffix.StartsWith('.'))
            {
                suffix = "." + suffix;
            }

            suffix = "*" + suffix;
        }

        var searchOption = RecursiveCheck.IsChecked == true ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        // 停止上一次扫描，开始新一代扫描
        _scanCts?.Cancel();
        _scanCts = new CancellationTokenSource();
        var token = _scanCts.Token;
        var generation = ++_scanGeneration;
        var queue = new ConcurrentQueue<(string FullPath, string GroupDir)>();
        _scanQueue = queue;

        _groups.Clear();
        _groupIndex.Clear();
        _drainTimer.Start();

        try
        {
            await Task.Run(() => ScanCore(folder, suffix, searchOption, queue, token), token);
        }
        catch (OperationCanceledException)
        {
            // 被新扫描替代
        }
        catch
        {
            // 扫描异常忽略（权限等）
        }
        finally
        {
            if (generation == _scanGeneration)
            {
                _drainTimer.Stop();
                DrainPending();
            }
        }
    }

    /// <summary>后台线程：枚举文件并入队（边读边由 UI 线程分批显示）。</summary>
    private static void ScanCore(
        string folder,
        string suffix,
        SearchOption searchOption,
        ConcurrentQueue<(string FullPath, string GroupDir)> queue,
        CancellationToken token)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, suffix, searchOption))
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                var directory = Path.GetDirectoryName(file) ?? folder;
                var relative = directory.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
                    ? directory[folder.Length..].TrimStart('\\', '/')
                    : directory;
                queue.Enqueue((file, relative));
            }
        }
        catch
        {
            // 读取失败（权限等）忽略剩余部分
        }
    }

    /// <summary>UI 线程：从队列取一批结果加入分组（每批限量避免卡顿）。</summary>
    private void DrainPending()
    {
        var count = 0;
        while (count < 200 && _scanQueue.TryDequeue(out var entry))
        {
            var group = GetOrCreateGroup(entry.GroupDir);
            group.Files.Add(new FileScanItem
            {
                FullPath = entry.FullPath,
                Directory = entry.GroupDir,
                FileName = Path.GetFileName(entry.FullPath),
            });
            count++;
        }
    }

    private ScanGroupViewModel GetOrCreateGroup(string relativeDir)
    {
        if (_groupIndex.TryGetValue(relativeDir, out var group))
        {
            return group;
        }

        group = new ScanGroupViewModel
        {
            Directory = relativeDir,
            Title = string.IsNullOrEmpty(relativeDir) ? Loc("Batch_GroupRoot") : relativeDir,
        };
        _groupIndex[relativeDir] = group;
        _groups.Add(group);
        return group;
    }

    private void ToggleGroup_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ScanGroupViewModel group)
        {
            group.IsExpanded = !group.IsExpanded;
        }
    }

    private void SelectGroup_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ScanGroupViewModel group)
        {
            foreach (var file in group.Files)
            {
                file.IsSelected = true;
            }
        }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var group in _groups)
        {
            foreach (var file in group.Files)
            {
                file.IsSelected = true;
            }
        }
    }

    private void Invert_Click(object sender, RoutedEventArgs e)
    {
        foreach (var group in _groups)
        {
            foreach (var file in group.Files)
            {
                file.IsSelected = !file.IsSelected;
            }
        }
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        ResultFiles = _groups
            .SelectMany(g => g.Files)
            .Where(f => f.IsSelected)
            .Select(f => f.FullPath)
            .ToList();
        if (ResultFiles.Count == 0)
        {
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    /// <summary>导出扫描候选清单（供 AI 筛选）：提示词注释头 + 全部扫描文件路径。</summary>
    private void ExportList_Click(object sender, RoutedEventArgs e)
    {
        var files = _groups
            .SelectMany(g => g.Files)
            .Select(f => f.FullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (files.Count == 0)
        {
            AppDialog.Show(this, Loc("BatchAdd_Title"), Loc("Batch_ExportListEmpty"));
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = Loc("Batch_ExportList"),
            Filter = "清单文件 (*.txt)|*.txt",
            FileName = $"导入候选清单_{DateTime.Now:yyyyMMdd_HHmm}.txt",
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            ImportListService.Write(dialog.FileName, files.Select(f => new ListEntry(f, null)), BuildListPrompt());
            AppDialog.Show(this, Loc("BatchAdd_Title"), Loc("Batch_ExportListDone"));
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, Loc("BatchAdd_Title"), ex.Message);
        }
    }

    /// <summary>清单提示词：指导 AI 从候选中筛选真实入口并输出导入清单。</summary>
    private static string BuildListPrompt() => string.Join(Environment.NewLine, new[]
    {
        "# ==== 希敏工作空间 · 批量导入候选清单 ====",
        $"# 生成时间：{DateTime.Now:yyyy-MM-dd HH:mm}",
        "# 说明：本文件由「希敏工作空间」启动器生成，下面是扫描到的程序/文件候选清单，",
        "# 每行一个条目，格式：路径 或 路径|显示名（显示名可省略）。",
        "# 请从候选中挑出真正的「应用入口」（排除安装/卸载程序、崩溃报告、辅助进程、",
        "# 运行库、服务组件等），按相同格式输出一份新的导入清单（每行 路径|显示名，",
        "# 显示名建议用中文可读名），保存为 txt 文件。",
        "# 导入方式：",
        "#   1) 希敏工作空间 → 设置-实例 → 批量添加实例 → 导入清单（选择上面的 txt）",
        "#   2) 或由 agent 执行：HiminnWorkspace.App.exe --import-list \"清单.txt\"",
        "# 注意：导入自动按路径去重；显示名可留空（默认用文件名）。",
        "# ---- 候选列表开始 ----",
    });

    /// <summary>导入清单文件（AI 整理后的结果或手写清单）。</summary>
    private void ImportList_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc("Batch_ImportList"),
            Filter = "清单文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var entries = ImportListService.Read(dialog.FileName);
        if (entries.Count == 0)
        {
            AppDialog.Show(this, Loc("BatchAdd_Title"), Loc("Batch_ImportListEmpty"));
            return;
        }

        ResultImports = entries;
        DialogResult = true;
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;
}
