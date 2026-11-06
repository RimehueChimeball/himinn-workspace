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
using Wpf.Ui.Controls;

namespace HiminnWorkspace.App;

public partial class MainWindow : FluentWindow
{
    private readonly ObservableCollection<AppItem> _items = new();
    private readonly ICollectionView _view;
    private string _selectedTag = "全部";
    private string _searchText = string.Empty;

    public MainWindow()
    {
        InitializeComponent();

        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = FilterItem;
        AppGrid.ItemsSource = _view;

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
        var tags = new List<string> { "全部", "未分类" };
        tags.AddRange(_items
            .SelectMany(i => i.Tags)
            .Distinct()
            .OrderBy(t => t, StringComparer.CurrentCulture));

        TagList.ItemsSource = tags;

        _selectedTag = tags.Contains(_selectedTag) ? _selectedTag : "全部";
        TagList.SelectedItem = _selectedTag;

        _view.Refresh();
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        StatusText.Text = $"{_view.Cast<object>().Count()} 个应用";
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

    private void TagList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TagList.SelectedItem is string tag)
        {
            _selectedTag = tag;
            _view.Refresh();
            UpdateStatus();
        }
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择要添加的应用",
            Filter = "应用 (*.exe;*.lnk;*.url)|*.exe;*.lnk;*.url",
            Multiselect = true,
        };

        if (dialog.ShowDialog(this) == true)
        {
            AddFiles(dialog.FileNames);
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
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

        var dialog = new TagDialog(item.Tags) { Owner = this };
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
