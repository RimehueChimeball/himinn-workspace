using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>通用自绘对话框按钮组合。</summary>
public enum DialogButtons
{
    Ok,
    OkCancel,
    YesNo,
}

/// <summary>通用自绘对话框：40px 自绘标题栏 + 消息 + 按钮（替代系统 MessageBox）。</summary>
public partial class AppDialog : Wpf.Ui.Controls.FluentWindow
{
    public AppDialog()
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
    }

    public static bool Show(Window? owner, string title, string message, DialogButtons buttons = DialogButtons.Ok)
    {
        var dialog = new AppDialog();
        if (owner is not null)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        dialog.TitleText.Text = title;
        dialog.MessageText.Text = message;
        dialog.OkButton.Content = Loc("EditTag_Confirm");

        if (buttons != DialogButtons.Ok)
        {
            dialog.CancelButton.Visibility = Visibility.Visible;
            dialog.CancelButton.Content = Loc("CloseAsk_Cancel");

            if (buttons == DialogButtons.YesNo)
            {
                dialog.OkButton.Content = Loc("Dialog_Yes");
                dialog.CancelButton.Content = Loc("Dialog_No");
            }
        }

        return dialog.ShowDialog() == true;
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
        }
    }
}
