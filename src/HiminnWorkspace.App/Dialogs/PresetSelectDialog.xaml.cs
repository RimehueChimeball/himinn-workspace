using System.Windows;
using System.Windows.Shell;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>预设快捷入口（任务栏按钮 / 系统实例共用）。</summary>
public sealed record PresetEntry(string Key, string Name, string Glyph, string? Page, string? ShellPath);

/// <summary>预设选择对话框：列出指定入口供选择（任务栏按钮 / 系统入口添加）。</summary>
public partial class PresetSelectDialog : Window
{
    public PresetSelectDialog(string title, IEnumerable<PresetEntry> entries)
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        TitleText.Text = title;
        PresetList.ItemsSource = entries.ToList();
    }

    /// <summary>用户选中的预设（取消时为 null）。</summary>
    public PresetEntry? Selected { get; private set; }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is PresetEntry entry)
        {
            Selected = entry;
            DialogResult = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
