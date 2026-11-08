using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using HiminnWorkspace.App.Helpers;
using HiminnWorkspace.App.Services;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>
/// 通过“添加历史清单”添加实例：列出所有曾添加过的对象（去重后的记录），
/// 支持编辑名称/路径/固化字符串，可添加到实例或保存更新清单。
/// </summary>
public partial class InstanceHistoryDialog : Window
{
    private List<HistoryEntry> _entries = new();

    public InstanceHistoryDialog()
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        RefreshList();
    }

    /// <summary>用户确认“添加到实例”时返回的条目（Type 为扩展名，Path 为实际目标路径）。</summary>
    public HistoryEntry? ResultEntry { get; private set; }

    private void RefreshList()
    {
        _entries = InstanceHistory.Load()
            .OrderByDescending(e => e.Time, StringComparer.Ordinal)
            .ToList();
        HistoryList.ItemsSource = _entries;
        EmptyHint.Visibility = _entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void HistoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HistoryList.SelectedItem is not HistoryEntry entry)
        {
            return;
        }

        NameBox.Text = entry.Name;
        PathBox.Text = entry.Path;
        TargetBox.Text = entry.TargetString;
        TypeText.Text = entry.TypeLabel;

        // 非可执行目标且尚无历史备份时，从文件读取固化字符串（.url 读 URL、文件夹存路径）作为预填
        if (!Launcher.IsExecutableType(entry.Type) && string.IsNullOrWhiteSpace(TargetBox.Text))
        {
            if (File.Exists(entry.Path) || Directory.Exists(entry.Path))
            {
                TargetBox.Text = Launcher.ReadFrozenString(entry.Path);
            }
        }
    }

    private HistoryEntry? BuildEntry()
    {
        var path = PathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var type = (HistoryList.SelectedItem as HistoryEntry)?.Type ?? string.Empty;
        return new HistoryEntry
        {
            Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Type = type,
            Name = NameBox.Text.Trim(),
            Path = path,
            TargetString = TargetBox.Text.Trim(),
        };
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var entry = BuildEntry();
        if (entry is null)
        {
            AppDialog.Show(this, Loc("About_Name"), Loc("History_NeedPath"));
            return;
        }

        if (!Launcher.IsExecutableType(entry.Type) && string.IsNullOrWhiteSpace(entry.TargetString))
        {
            AppDialog.Show(this, Loc("About_Name"), Loc("History_NeedTarget"));
            return;
        }

        ResultEntry = entry;
        InstanceHistory.Record(entry.Name, entry.Type, entry.Path, entry.TargetString);
        DialogResult = true;
    }

    private void SaveUpdate_Click(object sender, RoutedEventArgs e)
    {
        var entry = BuildEntry();
        if (entry is null)
        {
            AppDialog.Show(this, Loc("About_Name"), Loc("History_NeedPath"));
            return;
        }

        InstanceHistory.Record(entry.Name, entry.Type, entry.Path, entry.TargetString);
        RefreshList();

        // 保持当前条目的选中（列表按时间重排）
        HistoryList.SelectedItem = _entries.FirstOrDefault(x =>
            string.Equals(x.Path, entry.Path, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.TargetString, entry.TargetString, StringComparison.Ordinal));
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
