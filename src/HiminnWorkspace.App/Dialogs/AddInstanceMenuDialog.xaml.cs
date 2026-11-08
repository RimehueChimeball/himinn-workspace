using System.Windows;
using System.Windows.Shell;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>添加实例模式。</summary>
public enum AddInstanceMode
{
    None,
    Single,
    Batch,
    List,
    Cli,
}

/// <summary>添加实例的三行按钮菜单对话框。</summary>
public partial class AddInstanceMenuDialog : Window
{
    public AddInstanceMenuDialog()
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
    }

    public AddInstanceMode Mode { get; private set; } = AddInstanceMode.None;

    private void Single_Click(object sender, RoutedEventArgs e)
    {
        Mode = AddInstanceMode.Single;
        DialogResult = true;
    }

    private void Batch_Click(object sender, RoutedEventArgs e)
    {
        Mode = AddInstanceMode.Batch;
        DialogResult = true;
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        Mode = AddInstanceMode.List;
        DialogResult = true;
    }

    private void Cli_Click(object sender, RoutedEventArgs e)
    {
        Mode = AddInstanceMode.Cli;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
