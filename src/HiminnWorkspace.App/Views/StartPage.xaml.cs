using System.Windows;
using System.Windows.Controls;

namespace HiminnWorkspace.App.Views;

/// <summary>开始页：光遇风格（左侧 30% 公告、右侧居中进入按钮、顶部菜单）。</summary>
public partial class StartPage : UserControl
{
    /// <summary>请求进入主页。</summary>
    public event Action? EnterRequested;

    /// <summary>请求打开设置。</summary>
    public event Action? SettingsRequested;

    public StartPage()
    {
        InitializeComponent();
    }

    private void Enter_Click(object sender, RoutedEventArgs e) => EnterRequested?.Invoke();

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.ContextMenu is not null)
        {
            element.ContextMenu.IsOpen = true;
        }
    }

    private void MenuEnter_Click(object sender, RoutedEventArgs e) => EnterRequested?.Invoke();

    private void MenuSettings_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();
}
