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
        ScanMask.Visibility = Visibility.Visible;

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
                ScanMask.Visibility = Visibility.Collapsed;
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
            // 只导出候选清单（纯条目）
            ImportListService.Write(dialog.FileName, files.Select(f => new ListEntry(f, null)));
            AppDialog.Show(this, Loc("BatchAdd_Title"), Loc("Batch_ExportListDone"));
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, Loc("BatchAdd_Title"), ex.Message);
        }
    }

    /// <summary>弹出「让 AI 筛选」提示词窗口（复制提示词给 AI/agent）。</summary>
    private void LetAiFilter_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AIFilterDialog(BuildListPrompt()) { Owner = this };
        dialog.ShowDialog();
    }

    /// <summary>导入提示词：指导 AI 从候选清单中筛选真实入口并输出标准导入清单。</summary>
    private static string BuildListPrompt() => string.Join(Environment.NewLine, new[]
    {
        "你是程序入口筛选助手。用户会给你一份候选文件清单（txt），每行一个文件路径，可能混杂安装包、卸载程序、辅助进程等。",
        "",
        "请完成：",
        "1. 从候选中挑出真正的「应用入口」程序，排除：",
        "   - 安装 / 卸载程序（setup、install、uninstall、unins* 等）",
        "   - 崩溃报告、错误收集、更新器、辅助进程、服务组件",
        "   - 运行库（vcredist、.NET 运行时、游戏运行库等）",
        "   - 命令行工具、驱动工具、示例程序",
        "   - 重复项（同一程序的不同副本、已被快捷方式覆盖的 exe）",
        "2. 对每个入口输出一行：路径|显示名",
        "   - 显示名用简短可读的中文名（如「星星战记」）；不确定时可留空。",
        "   - 路径必须与清单中完全一致，不要改写或补全。",
        "3. 只输出清单本身：每行一个条目，不要编号、不要表格、不要解释。",
        "4. 结果保存为 UTF-8 编码的 txt 文件。",
        "",
        "导入方式（二选一）：",
        "- 用户手动：希敏工作空间 → 设置-实例 → 批量添加实例 → 导入清单，选择输出文件。",
        "- agent 自动：HiminnWorkspace.App.exe --import-list \"输出清单.txt\"（程序按路径去重后自动导入）。",
        "",
        "注意：导入自动按路径去重；显示名可留空（默认用文件名）。",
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
