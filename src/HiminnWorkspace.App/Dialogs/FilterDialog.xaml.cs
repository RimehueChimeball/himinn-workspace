using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>筛选编辑对话框：主标签通配输入 + 多个次标签条件。</summary>
public partial class FilterDialog : Wpf.Ui.Controls.FluentWindow
{
    private readonly ObservableCollection<string> _tags = new();
    private readonly List<string> _existing = new();

    public FilterDialog(string primaryFilter, IEnumerable<string> tags, IEnumerable<string> existingTags,
        bool typeEnabled = false, string typeExtension = "")
    {
        InitializeComponent();

        PrimaryFilterBox.Text = string.IsNullOrWhiteSpace(primaryFilter) ? "/*" : primaryFilter;
        foreach (var tag in tags)
        {
            _tags.Add(tag);
        }

        _existing = existingTags.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        TagChips.ItemsSource = _tags;

        TypeFilterCheck.IsChecked = typeEnabled;
        TypeFilterBox.Text = typeExtension;
        TypeFilterBox.IsEnabled = typeEnabled;
    }

    public string ResultPrimaryFilter =>
        string.IsNullOrWhiteSpace(PrimaryFilterBox.Text) ? "/*" : PrimaryFilterBox.Text.Trim();

    public List<string> ResultTags => _tags.ToList();

    public bool ResultTypeEnabled => TypeFilterCheck.IsChecked == true;

    public string ResultTypeExtension => ResultTypeEnabled ? TypeFilterBox.Text.Trim() : string.Empty;

    private void TypeFilterCheck_Changed(object sender, RoutedEventArgs e) =>
        TypeFilterBox.IsEnabled = TypeFilterCheck.IsChecked == true;

    private void AddTag_Click(object sender, RoutedEventArgs e) => AddCurrentTag();

    private void TagInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddCurrentTag();
            e.Handled = true;
        }
    }

    private void AddCurrentTag()
    {
        var tag = TagInput.Text.Trim();
        if (!TagRules.IsValid(tag))
        {
            return;
        }

        if (_tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
        {
            TagInput.Clear();
            return;
        }

        _tags.Add(tag);
        TagInput.Clear();
    }

    private void RemoveTag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: string tag })
        {
            _tags.Remove(tag);
        }
    }

    private void TagInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        var text = TagInput.Text.Trim();
        var matches = _existing
            .Where(t => !_tags.Contains(t, StringComparer.OrdinalIgnoreCase) &&
                        (string.IsNullOrEmpty(text) || t.Contains(text, StringComparison.OrdinalIgnoreCase)))
            .Take(10)
            .ToList();

        SuggestionList.ItemsSource = matches;
        SuggestionList.Visibility = matches.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SuggestionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SuggestionList.SelectedItem is not string tag)
        {
            return;
        }

        TagInput.Text = tag;
        SuggestionList.SelectedItem = null;
        SuggestionList.Visibility = Visibility.Collapsed;
        TagInput.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape)
        {
            DialogResult = false;
        }
    }
}
