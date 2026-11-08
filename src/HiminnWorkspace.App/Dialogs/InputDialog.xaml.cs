using System.Windows;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>通用文本输入对话框。</summary>
public partial class InputDialog : Wpf.Ui.Controls.FluentWindow
{
    public InputDialog(string initialText = "", string? hint = null)
    {
        InitializeComponent();
        InputBox.Text = initialText;
        if (!string.IsNullOrEmpty(hint))
        {
            HintText.Text = hint;
        }

        Loaded += (_, _) => InputBox.Focus();
    }

    public string InputText => InputBox.Text;

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape)
        {
            DialogResult = false;
        }
        else if (e.Key == System.Windows.Input.Key.Enter)
        {
            DialogResult = true;
        }
    }
}
