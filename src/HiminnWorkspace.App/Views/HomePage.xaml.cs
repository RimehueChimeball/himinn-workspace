using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using HiminnWorkspace.App.Dialogs;
using HiminnWorkspace.App.Models;
using HiminnWorkspace.App.Services;
using Microsoft.Win32;

namespace HiminnWorkspace.App.Views;

/// <summary>标签胶囊的可选状态模型。</summary>
public sealed class TagChoice : INotifyPropertyChanged
{
    private bool _isSelected;

    public string Name { get; init; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>主页：搜索、标签筛选、应用网格。</summary>
public partial class HomePage : UserControl
{
    private readonly ObservableCollection<AppItem> _items = new();
    private readonly ObservableCollection<TagChoice> _tags = new();
    private readonly ICollectionView _view;
    private string _selectedTag = "全部";
    private string _searchText = string.Empty;

    public HomePage()
    {
        InitializeComponent();

        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = FilterItem;
        AppGrid.ItemsSource = _view;
        TagList.ItemsSource = _tags;

        foreach (var saved in Storage.Load())
        {
            _items.Add(CreateItem(saved.ExecutablePath, saved.Name, saved.Tags));
        }

        RefreshTags();
    }

    private static AppItem CreateItem(string path, string name, IEnumerable<string> tags)
    {
        var item = new AppItem
        {
            Name = name,
            ExecutablePath = path,
            Icon = IconExtractor.GetIcon(path),
        };

        foreach (var tag in tags)
        {
            item.Tags.Add(tag);
        }

        return item;
    }

    private bool FilterItem(object obj)
    {
        if (obj is not AppItem item)
        {
            return false;
        }

        if (_selectedTag == "未分类")
        {
            if (item.Tags.Count > 0)
            {
                return false;
            }
        }
        else if (_selectedTag != "全部" && !item.Tags.Contains(_selectedTag))
        {
            return false;
        }

        if (_searchText.Length > 0 &&
            !item.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase) &&
            !item.ExecutablePath.Contains(_searchText, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private void RefreshTags()
    {
        var names = new List<string> { "全部", "未分类" };
        names.AddRange(_items
            .SelectMany(i => i.Tags)
            .Distinct()
            .OrderBy(t => t, StringComparer.CurrentCulture));

        _tags.Clear();
        foreach (var name in names)
        {
            _tags.Add(new TagChoice { Name = name, IsSelected = name == _selectedTag });
        }

        if (!names.Contains(_selectedTag))
        {
            _selectedTag = "全部";
            _tags[0].IsSelected = true;
        }

        _view.Refresh();
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        if (StatusText is null)
        {
            return;
        }

        var format = Application.Current?.TryFindResource("Home_StatusFormat") as string ?? "{0} 个应用";
        StatusText.Text = string.Format(format, _view.Cast<object>().Count());
    }

    private void AddFiles(IEnumerable<string> files)
    {
        var changed = false;

        foreach (var file in files)
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext is not (".exe" or ".lnk" or ".url"))
            {
                continue;
            }

            if (_items.Any(i => string.Equals(i.ExecutablePath, file, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var name = Path.GetFileNameWithoutExtension(file);
            _items.Add(CreateItem(file, name, Array.Empty<string>()));
            changed = true;
        }

        if (changed)
        {
            RefreshTags();
            Storage.Save(_items);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchText = SearchBox.Text.Trim();
        _view.Refresh();
        UpdateStatus();
    }

    private void TagChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: TagChoice choice })
        {
            return;
        }

        _selectedTag = choice.Name;
        foreach (var tag in _tags)
        {
            tag.IsSelected = tag.Name == choice.Name;
        }

        _view.Refresh();
        UpdateStatus();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择要添加的应用",
            Filter = "应用 (*.exe;*.lnk;*.url)|*.exe;*.lnk;*.url",
            Multiselect = true,
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            AddFiles(dialog.FileNames);
        }
    }

    private void Root_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            AddFiles(files);
            e.Handled = true;
        }
    }

    private void Card_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: AppItem item })
        {
            Launcher.Launch(item.ExecutablePath);
        }
    }

    private void EditTags_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item)
        {
            return;
        }

        var dialog = new TagDialog(item.Tags) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            item.Tags.Clear();
            foreach (var tag in dialog.Tags)
            {
                item.Tags.Add(tag);
            }

            RefreshTags();
            Storage.Save(_items);
        }
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item)
        {
            return;
        }

        _items.Remove(item);
        RefreshTags();
        Storage.Save(_items);
    }
}
