using System.Windows;
using System.Windows.Shell;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>CLI 语句块编辑对话框（名称/文本/空格/分类）。</summary>
public partial class CliBlockEditDialog : Window
{
    public CliBlockEditDialog(string name = "", string text = "", int prefixSpaces = 0,
        int suffixSpaces = 0, string category = "默认")
    {
        InitializeComponent();
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);
        NameBox.Text = name;
        TextBox.Text = text;
        PrefixBox.Text = prefixSpaces.ToString();
        SuffixBox.Text = suffixSpaces.ToString();
        CategoryBox.Text = category;
    }

    public string ResultName => NameBox.Text.Trim();

    public string ResultText => TextBox.Text;

    public int ResultPrefixSpaces => int.TryParse(PrefixBox.Text.Trim(), out var value) ? Math.Clamp(value, 0, 32) : 0;

    public int ResultSuffixSpaces => int.TryParse(SuffixBox.Text.Trim(), out var value) ? Math.Clamp(value, 0, 32) : 0;

    public string ResultCategory => string.IsNullOrWhiteSpace(CategoryBox.Text) ? "默认" : CategoryBox.Text.Trim();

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
