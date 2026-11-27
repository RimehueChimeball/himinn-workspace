using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>实例详情编辑对话框：备注（显示名）+ 目标文件路径 + 可选自定义图标。</summary>
public partial class InstanceEditDialog : Wpf.Ui.Controls.FluentWindow
{
    public InstanceEditDialog(string displayName, string filePath, string? customIconPath = null,
        string? customRunner = null, bool hidePath = false)
    {
        InitializeComponent();
        DisplayNameBox.Text = displayName;
        PathBox.Text = filePath;
        if (hidePath)
        {
            // 自定义实例（CLI 指令）/ 系统入口没有可编辑文件路径
            PathLabel.Visibility = Visibility.Collapsed;
            PathRow.Visibility = Visibility.Collapsed;
        }

        CustomIconBox.Text = customIconPath ?? string.Empty;
        UseCustomIconCheck.IsChecked = !string.IsNullOrWhiteSpace(customIconPath);
        CustomIconRow.IsEnabled = UseCustomIconCheck.IsChecked == true;
        UseCustomIconCheck.Checked += (_, _) => CustomIconRow.IsEnabled = true;
        UseCustomIconCheck.Unchecked += (_, _) => CustomIconRow.IsEnabled = false;
        RunnerBox.Text = customRunner ?? string.Empty;
    }

    public string ResultDisplayName => DisplayNameBox.Text.Trim();

    public string ResultFilePath => PathBox.Text.Trim();

    public bool ResultUseCustomIcon => UseCustomIconCheck.IsChecked == true;

    public string ResultCustomIconPath => ResultUseCustomIcon ? CustomIconBox.Text.Trim() : string.Empty;

    public string? ResultCustomRunner => string.IsNullOrWhiteSpace(RunnerBox.Text) ? null : RunnerBox.Text.Trim();

    private void BrowseRunner_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择执行程序",
            Filter = "程序 (*.exe)|*.exe|所有文件 (*.*)|*.*",
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) == true)
        {
            RunnerBox.Text = dialog.FileName;
        }
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add App",
            Filter = "应用 (*.exe;*.lnk;*.url;*.bat;*.cmd;*.ps1)|*.exe;*.lnk;*.url;*.bat;*.cmd;*.ps1|所有文件 (*.*)|*.*",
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

    private void BrowseIcon_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择图标",
            Filter = "图标/图片 (*.ico;*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.ico;*.png;*.jpg;*.jpeg;*.bmp;*.gif|程序 (*.exe;*.dll)|*.exe;*.dll",
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) == true)
        {
            CustomIconBox.Text = dialog.FileName;
        }
    }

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
