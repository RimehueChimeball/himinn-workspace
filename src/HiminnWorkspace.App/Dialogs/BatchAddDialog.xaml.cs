using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Shell;
using Microsoft.Win32;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>扫描结果项。</summary>
public sealed class FileScanItem : INotifyPropertyChanged
{
    public string FullPath { get; init; } = string.Empty;
    public string Directory { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;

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

/// <summary>批量添加实例对话框：扫描文件夹并按后缀列出文件，勾选后添加。</summary>
public partial class BatchAddDialog : Window
{
    private readonly ObservableCollection<FileScanItem> _files = new();

    public BatchAddDialog()
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        FileList.ItemsSource = _files;
    }

    public List<string> ResultFiles { get; private set; } = new();

    public string? ResultRunner => string.IsNullOrWhiteSpace(RunnerBox.Text) ? null : RunnerBox.Text.Trim();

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

    private void Scan_Click(object sender, RoutedEventArgs e)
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
        _files.Clear();
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, suffix, searchOption))
            {
                var directory = Path.GetDirectoryName(file) ?? folder;
                var relative = directory.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
                    ? directory[folder.Length..].TrimStart('\\', '/')
                    : directory;
                _files.Add(new FileScanItem
                {
                    FullPath = file,
                    Directory = string.IsNullOrEmpty(relative) ? folder : relative,
                    FileName = Path.GetFileName(file),
                });
            }
        }
        catch
        {
            // 读取失败忽略
        }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _files)
        {
            item.IsSelected = true;
        }
    }

    private void Invert_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _files)
        {
            item.IsSelected = !item.IsSelected;
        }
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        ResultFiles = _files.Where(f => f.IsSelected).Select(f => f.FullPath).ToList();
        if (ResultFiles.Count == 0)
        {
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
