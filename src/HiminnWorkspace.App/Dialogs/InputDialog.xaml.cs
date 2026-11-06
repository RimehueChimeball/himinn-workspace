using System.Windows;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>通用文本输入对话框。</summary>
public partial class InputDialog : Wpf.Ui.Controls.FluentWindow
{
    public InputDialog(string initialText = "")
    {
        InitializeComponent();
        InputBox.Text = initialText;
        Loaded += (_, _) => InputBox.Focus();
    }

    public string InputText => InputBox.Text;

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
