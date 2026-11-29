using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using HiminnWorkspace.App.Dialogs;
using HiminnWorkspace.App.Helpers;
using HiminnWorkspace.App.Models;
using HiminnWorkspace.App.Services;
using Microsoft.Win32;

namespace HiminnWorkspace.App.Views;

/// <summary>主页上的一个条目（集合或实例）。</summary>
public sealed class TileItem : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private AppItem? _app;
    private List<ImageSource?> _preview = new();

    public bool IsCollection { get; init; }
    public bool IsUpButton { get; init; }
    public string Name { get; init; } = string.Empty;
    public string FullPath { get; init; } = string.Empty;
    public string? IconGlyph { get; init; }

    /// <summary>实例条目绑定的数据；图标异步加载完成后通过通知刷新。</summary>
    public AppItem? App
    {
        get => _app;
        set
        {
            if (ReferenceEquals(_app, value))
            {
                return;
            }

            if (_app != null)
            {
                _app.PropertyChanged -= OnAppPropertyChanged;
            }

            _app = value;
            if (_app != null)
            {
                _app.PropertyChanged += OnAppPropertyChanged;
            }
        }
    }

    /// <summary>集合预览图标；图标加载完成后重建列表并通知刷新。</summary>
    public List<ImageSource?> Preview
    {
        get => _preview;
        set
        {
            _preview = value ?? new();
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(ShowPreview));
            OnPropertyChanged(nameof(ShowFolderGlyph));
        }
    }

    public ImageSource? Icon => App?.Icon;

    public bool ShowPreview => IsCollection && Preview.Count > 0;

    public bool ShowFolderGlyph => IsCollection && Preview.Count == 0;

    private void OnAppPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppItem.Icon))
        {
            OnPropertyChanged(nameof(Icon));
        }
    }

    private void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>移动端风格主页：集合（tag 路径）、实例网格、空白处下滑搜索。</summary>
public partial class HomePage : UserControl
{
    private readonly ObservableCollection<AppItem> _items = new();
    private readonly List<string> _path = new();
    private Point? _dragStart;
    private Point? _tileDragStart;
    private TileItem? _tileDragItem;
    private bool _suppressTileClick;
    private bool _editMode;

    /// <summary>图标异步加载计数：全部就绪后重建一次页面（刷新集合预览图标）。</summary>
    private int _pendingIcons;

    /// <summary>加载代次：忽略过期加载任务的回调。</summary>
    private int _loadGeneration;

    /// <summary>主页搜索防抖计时器（输入停顿 200ms 后过滤）。</summary>
    private readonly DispatcherTimer _searchTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };

    public HomePage()
    {
        InitializeComponent();
        ReloadFromStorage();
        Loaded += (_, _) => Animations.SlideInUp(TileGrid, 18, 320);
        Storage.Changed += () => Dispatcher.BeginInvoke(ReloadFromStorage);
        _searchTimer.Tick += (_, _) =>
        {
            _searchTimer.Stop();
            ApplySearch();
        };
    }

    private void ReloadFromStorage()
    {
        var generation = ++_loadGeneration;
        _items.Clear();
        _pendingIcons = 0;
        foreach (var saved in Storage.Load())
        {
            var item = new AppItem
            {
                Name = AppImportService.NormalizeDisplayName(saved.Name, saved.SourcePath),
                ExecutablePath = saved.ExecutablePath,
                SourcePath = saved.SourcePath,
                PrimaryTag = saved.PrimaryTag,
                Extension = saved.Extension,
                CustomIconPath = saved.CustomIconPath,
                CustomRunner = saved.CustomRunner,
                Icon = null,
            };

            // 图标后台提取（避免加载时同步提取阻塞 UI）
            _pendingIcons++;
            var iconPath = saved.ExecutablePath;
            var customIconPath = saved.CustomIconPath;
            _ = Task.Run(() =>
            {
                var icon = !string.IsNullOrWhiteSpace(customIconPath)
                    ? IconExtractor.GetCustomIcon(customIconPath) ?? IconExtractor.GetIcon(iconPath)
                    : IconExtractor.GetIcon(iconPath);

                Dispatcher.BeginInvoke(() =>
                {
                    if (generation != _loadGeneration)
                    {
                        return;
                    }

                    if (icon is not null)
                    {
                        item.Icon = icon;
                    }

                    // 全部图标加载完成：重建一次，让集合预览拿到完整图标
                    if (--_pendingIcons == 0)
                    {
                        Refresh();
                    }
                });
            });
            foreach (var tag in saved.Tags)
            {
                item.Tags.Add(tag);
            }

            _items.Add(item);
        }

        Refresh();
    }

    private static List<string> SplitPath(string? primaryTag)
    {
        if (string.IsNullOrWhiteSpace(primaryTag))
        {
            return new List<string>();
        }

        // 兼容 Linux 风格路径："/游戏/FPS"；"/" 视为根目录
        var trimmed = primaryTag.Trim().TrimStart('/', '\\').TrimEnd('/', '\\');
        if (string.IsNullOrEmpty(trimmed))
        {
            return new List<string>();
        }

        return trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
    }

    private static bool StartsWithPath(List<string> segments, List<string> path)
    {
        if (segments.Count < path.Count)
        {
            return false;
        }

        for (var i = 0; i < path.Count; i++)
        {
            if (!string.Equals(segments[i], path[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private void Refresh()
    {
        var tiles = new List<TileItem>();

        // 集合优先：当前路径下的下一级集合
        var collections = new SortedSet<string>(StringComparer.CurrentCulture);
        foreach (var app in _items)
        {
            var segments = SplitPath(app.PrimaryTag);
            if (!StartsWithPath(segments, _path) || segments.Count <= _path.Count)
            {
                continue;
            }

            collections.Add(segments[_path.Count]);
        }

        foreach (var name in collections)
        {
            var childPath = _path.Append(name).ToList();
            var preview = new List<ImageSource?>();
            foreach (var app in _items)
            {
                var segments = SplitPath(app.PrimaryTag);
                if (segments.Count >= childPath.Count && StartsWithPath(segments, childPath))
                {
                    preview.Add(app.Icon);
                    if (preview.Count >= 9)
                    {
                        break;
                    }
                }
            }

            tiles.Add(new TileItem
            {
                IsCollection = true,
                Name = name,
                FullPath = string.Join('/', childPath),
                Preview = preview,
            });
        }

        // 实例：主标签与当前路径完全一致，按名称排序
        foreach (var app in _items
                     .Where(a =>
                     {
                         var segments = SplitPath(a.PrimaryTag);
                         return segments.Count == _path.Count && StartsWithPath(segments, _path);
                     })
                     .OrderBy(a => a.Name, StringComparer.CurrentCulture))
        {
            tiles.Add(new TileItem { IsCollection = false, Name = app.Name, App = app });
        }

        // 编辑集合模式：在开头插入“上级页面”按钮（拖出嵌套用；不写入数据、不进预览）
        if (_editMode && _path.Count > 0)
        {
            tiles.Insert(0, new TileItem
            {
                IsUpButton = true,
                Name = Loc("Home_UpPage"),
                FullPath = string.Join('/', _path.Take(_path.Count - 1)),
                IconGlyph = "\uED25",
            });
        }

        TileGrid.ItemsSource = tiles;
        EmptyState.Visibility = tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (_path.Count > 0)
        {
            CollectionHeader.Visibility = Visibility.Visible;
            CollectionTitle.Text = _path[^1];
            // 统一返回按钮：上级是主页显示叉叉，否则左箭头
            BackGlyph.Text = _path.Count == 1 ? "\uE711" : "\uE72B";
        }
        else
        {
            CollectionHeader.Visibility = Visibility.Collapsed;
        }
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    /// <summary>重播主页进入动画（开始页进入主页时使用）。</summary>
    public void PlayIntroAnimation() => Animations.SlideInUp(TileGrid, 18, 320);

    /// <summary>从磁盘重新加载实例（外部导入/变更后刷新主页）。</summary>
    public void ReloadFromDisk() => ReloadFromStorage();

    private void NavigateTo(List<string> path)
    {
        _path.Clear();
        _path.AddRange(path);
        Refresh();

        Animations.SlideInUp(ContentLayer, 14, 300);
    }

    private void Tile_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_suppressTileClick)
        {
            _suppressTileClick = false;
            return;
        }

        if (sender is not FrameworkElement { Tag: TileItem tile })
        {
            return;
        }

        if (tile.IsUpButton)
        {
            NavigateTo(tile.FullPath.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList());
            return;
        }

        if (tile.IsCollection)
        {
            NavigateTo(tile.FullPath.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList());
            return;
        }

        if (tile.App is not null)
        {
            var app = tile.App;
            var outcome = Launcher.Execute(app);

            // 每次启动都检查目标是否缺失；缺失时提示（已有历史备份可在设置中存为指令）
            if (outcome.Missing)
            {
                app.FileMissing = true;
                AppDialog.Show(Window.GetWindow(this), Loc("About_Name"),
                    string.Format(Loc("Instance_MissingHint"), app.ExecutablePath));
                return;
            }

            app.FileMissing = false;
            if (!string.IsNullOrWhiteSpace(outcome.FrozenString) &&
                !string.Equals(outcome.FrozenString, app.TargetString, StringComparison.Ordinal))
            {
                // 非可执行目标：固化字符串（.url 读 URL、文件夹存路径），并追加到历史清单
                app.TargetString = outcome.FrozenString;
                InstanceHistory.Record(app.Name, app.Extension, app.SourcePath ?? app.ExecutablePath, app.TargetString);
                Storage.Save(_items);
            }
        }
    }

    private void Tile_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: TileItem tile })
        {
            _tileDragStart = e.GetPosition(this);
            _tileDragItem = tile;
            _suppressTileClick = false;
        }
    }

    private void Tile_MouseMove(object sender, MouseEventArgs e)
    {
        if (_tileDragStart is null || _tileDragItem is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _tileDragStart.Value.X) <= 12 &&
            Math.Abs(position.Y - _tileDragStart.Value.Y) <= 12)
        {
            return;
        }

        if (!_editMode || _tileDragItem.IsUpButton)
        {
            // 非编辑集合模式：拖动不触发分类，也不触发点击
            _tileDragStart = null;
            _tileDragItem = null;
            _suppressTileClick = true;
            return;
        }

        var dragged = _tileDragItem;
        _tileDragStart = null;
        _tileDragItem = null;
        _suppressTileClick = true;

        var source = sender as FrameworkElement;
        if (source is not null)
        {
            source.Opacity = 0.4;
        }

        DragDrop.DoDragDrop((DependencyObject)sender, dragged, DragDropEffects.Move);

        if (source is not null)
        {
            source.Opacity = 1.0;
        }
    }

    private void ToggleEditCollection_Click(object sender, RoutedEventArgs e)
    {
        if (_editMode)
        {
            ExitEditMode();
        }
        else
        {
            _editMode = true;
            EditModeHint.Visibility = Visibility.Visible;
            Refresh();
        }
    }

    /// <summary>退出编辑集合模式（供 Esc 键调用）。</summary>
    public void ExitEditMode()
    {
        _editMode = false;
        EditModeHint.Visibility = Visibility.Collapsed;
        Refresh();
    }

    /// <summary>是否处于编辑集合模式。</summary>
    public bool IsEditing => _editMode;

    private void Collection_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(TileItem)) is not TileItem dragged ||
            (sender as FrameworkElement)?.Tag is not TileItem target)
        {
            return;
        }

        if (target.IsUpButton)
        {
            if (dragged.IsCollection)
            {
                // 集合整体移出嵌套：去掉当前页面这一级前缀
                var collectionSegments = SplitPath(dragged.FullPath);
                var newPrefix = _path.Take(Math.Max(0, _path.Count - 1)).ToList();
                var skipCount = _path.Count;
                foreach (var app in _items)
                {
                    var segs = SplitPath(app.PrimaryTag);
                    if (segs.Count >= collectionSegments.Count && StartsWithPath(segs, collectionSegments))
                    {
                        var rest = segs.Skip(skipCount).ToList();
                        var newSegs = newPrefix.Concat(rest).ToList();
                        app.PrimaryTag = newSegs.Count == 0 ? null : "/" + string.Join('/', newSegs);
                    }
                }
            }
            else if (dragged.App is not null)
            {
                // 实例移到上级页面
                dragged.App.PrimaryTag = string.IsNullOrEmpty(target.FullPath) ? null : target.FullPath;
            }

            Storage.Save(_items);
            Refresh();
            e.Handled = true;
            return;
        }

        // 集合移入另一个集合（嵌套移动）
        if (target.IsCollection && dragged.IsCollection)
        {
            if (string.Equals(target.FullPath, dragged.FullPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var collectionSegments = SplitPath(dragged.FullPath);
            var targetSegments = SplitPath(target.FullPath);
            var newPrefix = targetSegments.Concat(new[] { dragged.Name }).ToList();
            foreach (var app in _items)
            {
                var segs = SplitPath(app.PrimaryTag);
                if (segs.Count >= collectionSegments.Count && StartsWithPath(segs, collectionSegments))
                {
                    var rest = segs.Skip(collectionSegments.Count).ToList();
                    var newSegs = newPrefix.Concat(rest).ToList();
                    app.PrimaryTag = "/" + string.Join('/', newSegs);
                }
            }

            Storage.Save(_items);
            Refresh();
            e.Handled = true;
            return;
        }

        if (!target.IsCollection || dragged.IsCollection || dragged.App is null)
        {
            return;
        }

        dragged.App.PrimaryTag = target.FullPath;
        Storage.Save(_items);
        Refresh();
        e.Handled = true;
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count == 0)
        {
            return;
        }

        NavigateTo(_path.Take(_path.Count - 1).ToList());
    }

    // ---------- 搜索（空白处下滑） ----------

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(this);

    private void Root_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => _dragStart = null;

    private void Root_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        // 编辑集合模式下禁用下滑搜索
        if (SearchLayer.Visibility == Visibility.Visible || _editMode)
        {
            return;
        }

        var position = e.GetPosition(this);
        if (position.Y - _dragStart.Value.Y > 60)
        {
            _dragStart = null;
            OpenSearch();
        }
    }

    private void OpenSearch()
    {
        SearchLayer.Visibility = Visibility.Visible;
        var transform = new TranslateTransform(0, -60);
        SearchPanel.RenderTransform = transform;
        SearchPanel.Opacity = 0;
        SearchPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-60, 0, TimeSpan.FromMilliseconds(220)));
        ContentLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(ContentLayer.Opacity, 0.2, TimeSpan.FromMilliseconds(220)));
        SearchBox.Focus();
    }

    private void SearchOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => CloseSearch();

    private void CloseSearch()
    {
        var transform = SearchPanel.RenderTransform as TranslateTransform ?? new TranslateTransform();
        SearchPanel.RenderTransform = transform;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180));
        fade.Completed += (_, _) => SearchLayer.Visibility = Visibility.Collapsed;
        SearchPanel.BeginAnimation(OpacityProperty, fade);
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -60, TimeSpan.FromMilliseconds(180)));
        ContentLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(180)));
        SearchBox.Text = string.Empty;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchTimer.Stop();
        _searchTimer.Start();
    }

    /// <summary>执行搜索过滤（防抖后调用）。</summary>
    private void ApplySearch()
    {
        var text = SearchBox.Text.Trim();
        var results = _items
            .Where(a => a.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                        a.ExecutablePath.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.Name, StringComparer.CurrentCulture)
            .Select(a => new TileItem { IsCollection = false, Name = a.Name, App = a })
            .ToList();
        SearchGrid.ItemsSource = results;
    }

    // ---------- 添加 / 拖入 / 右键 ----------

    private void AddApp_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add App",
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

    private void AddFiles(IEnumerable<string> files)
    {
        var changed = false;
        var copiedSources = new List<string>();
        foreach (var file in files)
        {
            try
            {
                if (!File.Exists(file))
                {
                    continue;
                }
            }
            catch
            {
                continue;
            }

            var fileExt = Path.GetExtension(file).ToLowerInvariant();
            if (fileExt is not (".exe" or ".lnk" or ".url" or ".bat" or ".cmd" or ".ps1"))
            {
                continue;
            }

            // 快捷方式/脚本复制到数据目录副本，exe 保持原路径
            var import = AppImportService.Import(file);
            var source = import.SourcePath;

            // 去重：按原始来源路径（旧数据无 SourcePath 时用 ExecutablePath）
            if (_items.Any(i => string.Equals(i.SourcePath ?? i.ExecutablePath, source, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var name = Path.GetFileNameWithoutExtension(source);
            _items.Add(new AppItem
            {
                Name = name,
                ExecutablePath = import.LaunchPath,
                SourcePath = source,
                Extension = import.Extension,
                Icon = IconExtractor.GetIcon(import.LaunchPath),
            });
            InstanceHistory.Record(name, import.Extension, source, null);
            if (import.Copied)
            {
                copiedSources.Add(source);
            }

            changed = true;
        }

        if (changed)
        {
            Storage.Save(_items);
            Refresh();
        }

        ShowImportCleanup(copiedSources);
    }

    /// <summary>导入成功后询问是否删除原件（默认勾选快捷方式，脚本不勾选，exe 不显示）。</summary>
    private void ShowImportCleanup(IEnumerable<string> sourcePaths)
    {
        var list = sourcePaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0)
        {
            return;
        }

        var dialog = new ImportCleanupDialog(list) { Owner = Window.GetWindow(this) };
        dialog.ShowDialog();
    }

    private void RunAsAdmin_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TileItem { App: { } item })
        {
            Launcher.RunAsAdmin(item.ExecutablePath);
        }
    }

    private void EditTags_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TileItem { App: { } item })
        {
            return;
        }

        var existing = _items
            .SelectMany(i => i.Tags)
            .Concat(_items.SelectMany(i => SplitPath(i.PrimaryTag)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var dialog = new TagEditorDialog(item.Tags, item.PrimaryTag, existing) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            item.Tags.Clear();
            foreach (var tag in dialog.ResultSecondaryTags)
            {
                item.Tags.Add(tag);
            }

            item.PrimaryTag = dialog.ResultPrimaryTag;
            Storage.Save(_items);
            Refresh();
        }
    }

    /// <summary>右键集合卡片：重命名集合（更新集合内所有实例的标签前缀）。</summary>
    private void RenameCollection_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TileItem { IsCollection: true } tile)
        {
            return;
        }

        var dialog = new InputDialog(tile.Name, Loc("Ctx_RenameCollectionHint")) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.InputText))
        {
            return;
        }

        var newName = dialog.InputText.Trim();
        if (string.Equals(newName, tile.Name, StringComparison.CurrentCulture))
        {
            return;
        }

        var oldSegments = SplitPath(tile.FullPath);
        var newSegments = _path.Append(newName).ToList();
        foreach (var app in _items)
        {
            var segs = SplitPath(app.PrimaryTag);
            if (segs.Count >= oldSegments.Count && StartsWithPath(segs, oldSegments))
            {
                var rest = segs.Skip(oldSegments.Count).ToList();
                var newSegs = newSegments.Concat(rest).ToList();
                app.PrimaryTag = "/" + string.Join('/', newSegs);
            }
        }

        Storage.Save(_items);
        Refresh();
    }

    /// <summary>右键集合卡片：清空集合（集合内实例移到当前页面层级）。</summary>
    private void CleanCollection_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TileItem { IsCollection: true } tile)
        {
            return;
        }

        var collectionSegments = SplitPath(tile.FullPath);
        foreach (var app in _items)
        {
            var segs = SplitPath(app.PrimaryTag);
            if (segs.Count >= collectionSegments.Count && StartsWithPath(segs, collectionSegments))
            {
                var rest = segs.Skip(collectionSegments.Count).ToList();
                var newSegs = _path.Concat(rest).ToList();
                app.PrimaryTag = newSegs.Count == 0 ? null : "/" + string.Join('/', newSegs);
            }
        }

        Storage.Save(_items);
        Refresh();
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TileItem { App: { } item })
        {
            return;
        }

        _items.Remove(item);
        Storage.Save(_items);
        Refresh();
    }

    /// <summary>打开对象所在位置：优先原件来源，其次数据目录副本；都不存在则报错。</summary>
    private void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TileItem { App: { } item })
        {
            return;
        }

        string? target = null;
        if (!string.IsNullOrWhiteSpace(item.SourcePath) &&
            (File.Exists(item.SourcePath) || Directory.Exists(item.SourcePath)))
        {
            target = item.SourcePath;
        }
        else if (File.Exists(item.ExecutablePath) || Directory.Exists(item.ExecutablePath))
        {
            target = item.ExecutablePath;
        }

        if (target is null)
        {
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"),
                string.Format(Loc("Ctx_OpenLocationFailed"), item.DisplayPath));
            return;
        }

        try
        {
            if (Directory.Exists(target))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "explorer.exe", $"\"{target}\"") { UseShellExecute = true });
            }
            else
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "explorer.exe", $"/select,\"{target}\"") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), ex.Message);
        }
    }
}
