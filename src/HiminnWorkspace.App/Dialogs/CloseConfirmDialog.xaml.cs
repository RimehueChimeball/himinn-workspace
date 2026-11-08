using System.Windows;
using System.Windows.Shell;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>关闭确认动作。</summary>
public enum CloseAction
{
    HideToTray,
    Exit,
}

/// <summary>自绘关闭确认对话框：选择隐藏到托盘/直接退出，并保留“关闭时询问”复选框。</summary>
public partial class CloseConfirmDialog : Window
{
    public CloseConfirmDialog(bool askOnClose, bool closeToTray)
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        AskOnCloseCheck.IsChecked = askOnClose;
        // 按当前设置初始化选中项，避免与存档不一致
        HideToTrayRadio.IsChecked = closeToTray;
        ExitRadio.IsChecked = !closeToTray;
    }

    public CloseAction ResultAction => ExitRadio.IsChecked == true ? CloseAction.Exit : CloseAction.HideToTray;

    public bool ResultAskOnClose => AskOnCloseCheck.IsChecked == true;

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape)
        {
            DialogResult = false;
        }
    }
}
