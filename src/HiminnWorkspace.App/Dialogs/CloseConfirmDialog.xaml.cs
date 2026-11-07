using System.Windows;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>关闭确认动作。</summary>
public enum CloseAction
{
    HideToTray,
    Exit,
}

/// <summary>自绘关闭确认对话框：选择隐藏到托盘/直接退出，并保留“关闭时询问”复选框。</summary>
public partial class CloseConfirmDialog : Wpf.Ui.Controls.FluentWindow
{
    public CloseConfirmDialog(bool askOnClose)
    {
        InitializeComponent();
        AskOnCloseCheck.IsChecked = askOnClose;
    }

    public CloseAction ResultAction { get; private set; } = CloseAction.HideToTray;

    public bool ResultAskOnClose => AskOnCloseCheck.IsChecked == true;

    private void HideToTray_Click(object sender, RoutedEventArgs e)
    {
        ResultAction = CloseAction.HideToTray;
        DialogResult = true;
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        ResultAction = CloseAction.Exit;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape)
        {
            DialogResult = false;
        }
    }
}
