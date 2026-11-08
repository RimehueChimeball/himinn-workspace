using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>清单条目 + 勾选状态。</summary>
public sealed class HistoryCheckItem : INotifyPropertyChanged
{
    public required HistoryEntry Entry { get; init; }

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

/// <summary>
/// 导入历史清单添加实例：列出清单中所有曾添加过的对象（同一对象只有一条），
/// 勾选后导入为实例。清单文件本身可直接编辑维护（和依赖清单一样）。
/// </summary>
public partial class InstanceHistoryDialog : Window
{
    private readonly ObservableCollection<HistoryCheckItem> _items = new();

    public InstanceHistoryDialog()
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        RefreshList();
    }

    /// <summary>用户勾选的条目（导入到实例）。</summary>
    public IReadOnlyList<HistoryEntry> SelectedEntries =>
        _items.Where(i => i.IsSelected).Select(i => i.Entry).ToList();

    private void RefreshList()
    {
        _items.Clear();
        foreach (var entry in InstanceHistory.Load().OrderByDescending(e => e.Time, StringComparer.Ordinal))
        {
            _items.Add(new HistoryCheckItem { Entry = entry });
        }

        HistoryList.ItemsSource = _items;
        EmptyHint.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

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

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        if (!_items.Any(i => i.IsSelected))
        {
            AppDialog.Show(this, Loc("About_Name"), Loc("History_NeedSelection"));
            return;
        }

        DialogResult = true;
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            InstanceHistory.EnsureFile();
            Process.Start(new ProcessStartInfo(InstanceHistory.FilePathForDisplay) { UseShellExecute = true });
        }
        catch
        {
            // 打开失败忽略
        }
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
        }
    }
}
