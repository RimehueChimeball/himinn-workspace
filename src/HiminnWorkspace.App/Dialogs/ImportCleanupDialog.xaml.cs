using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>清理清单项：导入时复制过的源文件（可勾选删除原件）。</summary>
public sealed class CleanupItem : INotifyPropertyChanged
{
    public string SourcePath { get; init; } = string.Empty;

    public string FileName => Path.GetFileName(SourcePath);

    /// <summary>类型标签（本地化）。</summary>
    public string TypeLabel
    {
        get
        {
            var ext = Path.GetExtension(SourcePath).ToLowerInvariant();
            var key = ext switch
            {
                ".lnk" => "Import_Type_Lnk",
                ".url" => "Import_Type_Url",
                ".bat" => "Import_Type_Bat",
                ".cmd" => "Import_Type_Cmd",
                ".ps1" => "Import_Type_Ps1",
                _ => null,
            };
            return key is null ? ext.ToUpperInvariant() : Loc(key);
        }
    }

    private bool _isSelected;

    /// <summary>是否勾选删除。默认勾选快捷方式（.lnk/.url），脚本不勾选。</summary>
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

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;
}

/// <summary>
/// 导入后询问对话框：列出已复制到数据目录的源文件，勾选后删除原位置文件。
/// 默认勾选 .lnk/.url（桌面快捷方式），脚本（.bat/.cmd/.ps1）默认不勾选；exe 不复制、不显示。
/// </summary>
public partial class ImportCleanupDialog : Window
{
    private readonly ObservableCollection<CleanupItem> _items = new();

    public ImportCleanupDialog(IEnumerable<string> sourcePaths)
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        foreach (var path in sourcePaths)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            _items.Add(new CleanupItem
            {
                SourcePath = path,
                IsSelected = ext is ".lnk" or ".url",
            });
        }

        FileList.ItemsSource = _items;
    }

    /// <summary>实际删除的文件数量。</summary>
    public int DeletedCount { get; private set; }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _items)
        {
            item.IsSelected = true;
        }
    }

    private void Invert_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _items)
        {
            item.IsSelected = !item.IsSelected;
        }
    }

    private void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = _items.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0)
        {
            AppDialog.Show(this, Loc("Import_CleanupTitle"), Loc("Import_CleanupNone"));
            return;
        }

        var failed = new List<string>();
        foreach (var item in selected)
        {
            try
            {
                if (File.Exists(item.SourcePath))
                {
                    File.Delete(item.SourcePath);
                }
            }
            catch
            {
                failed.Add(item.SourcePath);
            }
        }

        DeletedCount = selected.Count - failed.Count;
        if (failed.Count > 0)
        {
            AppDialog.Show(this, Loc("Import_CleanupTitle"),
                string.Format(Loc("Import_CleanupFailed"), string.Join("\n", failed)));
        }
        else
        {
            AppDialog.Show(this, Loc("Import_CleanupTitle"),
                string.Format(Loc("Import_CleanupDone"), DeletedCount));
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;
}
