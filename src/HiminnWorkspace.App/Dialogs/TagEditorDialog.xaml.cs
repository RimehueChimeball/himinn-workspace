using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App.Dialogs;

/// <summary>标签池条目。</summary>
public sealed class TagPoolItem
{
    public string Name { get; init; } = string.Empty;
    public bool IsPrimary { get; init; }
}

/// <summary>标签编辑对话框：主标签（从已有标签按顺序点击构建）+ 无限次标签。</summary>
public partial class TagEditorDialog : Wpf.Ui.Controls.FluentWindow
{
    private readonly List<string> _primaryPath = new();
    private readonly ObservableCollection<string> _secondary = new();
    private readonly List<string> _existing = new();

    public TagEditorDialog(IEnumerable<string> tags, string? primaryTag, IEnumerable<string> existingTags)
    {
        InitializeComponent();

        if (!string.IsNullOrWhiteSpace(primaryTag))
        {
            _primaryPath.AddRange(primaryTag
                .Trim()
                .Trim('/')
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0));
        }

        foreach (var tag in tags)
        {
            if (!_primaryPath.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                _secondary.Add(tag);
            }
        }

        _existing = existingTags.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        SecondaryList.ItemsSource = _secondary;
        RefreshAll();
    }

    public string? ResultPrimaryTag => _primaryPath.Count == 0 ? null : "/" + string.Join('/', _primaryPath);

    public List<string> ResultSecondaryTags => _secondary.ToList();

    private void RefreshAll()
    {
        PrimaryPathText.Text = _primaryPath.Count == 0 ? "/" : "/" + string.Join('/', _primaryPath);

        var pool = _primaryPath
            .Concat(_secondary)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.CurrentCulture)
            .Select(name => new TagPoolItem
            {
                Name = name,
                IsPrimary = _primaryPath.Contains(name, StringComparer.OrdinalIgnoreCase),
            })
            .ToList();

        TagPool.ItemsSource = pool;
    }

    // ---------- 主标签（点击标签池） ----------

    private void PoolTag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: TagPoolItem poolItem })
        {
            return;
        }

        var name = poolItem.Name;

        if (_primaryPath.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            // 从主路径移除，回到次标签
            _primaryPath.RemoveAll(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            _secondary.Add(name);
        }
        else
        {
            // 追加到主路径，并从次标签移除
            _primaryPath.Add(name);
            foreach (var existing in _secondary
                         .Where(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))
                         .ToList())
            {
                _secondary.Remove(existing);
            }
        }

        RefreshAll();
    }

    private void ClearPrimary_Click(object sender, RoutedEventArgs e)
    {
        foreach (var name in _primaryPath)
        {
            _secondary.Add(name);
        }

        _primaryPath.Clear();
        RefreshAll();
    }

    // ---------- 次标签 ----------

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

        if (_secondary.Contains(tag, StringComparer.OrdinalIgnoreCase) ||
            _primaryPath.Contains(tag, StringComparer.OrdinalIgnoreCase))
        {
            TagInput.Clear();
            return;
        }

        _secondary.Add(tag);
        TagInput.Clear();
        RefreshAll();
    }

    private void RemoveTag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: string tag })
        {
            _secondary.Remove(tag);
            RefreshAll();
        }
    }

    // ---------- 自动补全 ----------

    private void TagInput_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        var text = TagInput.Text.Trim();
        var matches = _existing
            .Where(t => !_secondary.Contains(t, StringComparer.OrdinalIgnoreCase) &&
                        !_primaryPath.Contains(t, StringComparer.OrdinalIgnoreCase) &&
                        (string.IsNullOrEmpty(text) || t.Contains(text, StringComparison.OrdinalIgnoreCase)))
            .Take(10)
            .ToList();

        SuggestionList.ItemsSource = matches;
        SuggestionList.Visibility = matches.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SuggestionList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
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
