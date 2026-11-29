using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>「让 AI 筛选」对话框：展示提示词，可一键复制后交给 AI / agent。</summary>
public partial class AIFilterDialog : Window
{
    public AIFilterDialog(string prompt)
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        PromptBox.Text = prompt;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(PromptBox.Text);
        }
        catch
        {
            // 剪贴板被占用等异常忽略
        }

        AppDialog.Show(this, Loc("AIFilter_Title"), Loc("AIFilter_Copied"));
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;
}
