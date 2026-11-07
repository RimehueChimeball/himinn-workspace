using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>实例详情编辑对话框：备注（显示名）+ 目标文件路径。</summary>
public partial class InstanceEditDialog : Wpf.Ui.Controls.FluentWindow
{
    public InstanceEditDialog(string displayName, string filePath)
    {
        InitializeComponent();
        DisplayNameBox.Text = displayName;
        PathBox.Text = filePath;
    }

    public string ResultDisplayName => DisplayNameBox.Text.Trim();

    public string ResultFilePath => PathBox.Text.Trim();

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add App",
            Filter = "应用 (*.exe;*.lnk;*.url)|*.exe;*.lnk;*.url",
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) == true)
        {
            PathBox.Text = dialog.FileName;
            if (string.IsNullOrWhiteSpace(DisplayNameBox.Text))
            {
                DisplayNameBox.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
            }
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
