using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using HiminnWorkspace.App.Dialogs;
using HiminnWorkspace.App.Helpers;
using HiminnWorkspace.App.Models;
using HiminnWorkspace.App.Services;
using Microsoft.Win32;

namespace HiminnWorkspace.App.Views;

/// <summary>预设主题色。</summary>
public sealed record AccentOption(string Name, string Hex);

/// <summary>内置工具条目（仅展示，点击无功能）。</summary>
public sealed record BuiltInTool(string Name, string Glyph, string Tag);

/// <summary>实例页筛选条件按钮。</summary>
public sealed class FilterChip
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public bool Enabled { get; init; }
}

/// <summary>设置页：顶部导航（返回/关于/系统/个性化）。</summary>
public partial class SettingsPage : UserControl
{
    /// <summary>请求返回主页（返回按钮）。</summary>
    public event Action? GoHomeRequested;

    /// <summary>请求打开 CLI 辅助（内置组件列表）。</summary>
    public event Action? CliRequested;

    private void BuiltInTool_Click(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not BuiltInTool tool)
        {
            return;
        }

        if (string.Equals(tool.Tag, "Cli", StringComparison.OrdinalIgnoreCase))
        {
            CliRequested?.Invoke();
        }
    }

    private static readonly List<AccentOption> Accents = new()
    {
        new("Accent_Blue", "#6DBBFF"),
        new("Accent_FluentBlue", "#0078D4"),
        new("Accent_SkyBlue", "#4CC2FF"),
        new("Accent_Teal", "#00B7C3"),
        new("Accent_Purple", "#8E7CFF"),
        new("Accent_Green", "#4CAF50"),
        new("Accent_Orange", "#FF9800"),
    };

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    private static List<AccentOption> GetAccentItems() =>
        Accents.Select(a => new AccentOption(Loc(a.Name), a.Hex)).ToList();

    private bool _initializing = true;
    private bool _loaded;
    private bool _updatingLanguage;
    private string _currentTab = "About";
    private readonly ObservableCollection<AppItem> _instanceItems = new();
    private readonly ObservableCollection<TaskBarItem> _taskBarItems = new();

    public SettingsPage()
    {
        InitializeComponent();
        PopulateFonts();
        AccentColorBox.ItemsSource = GetAccentItems();
        AccentColorBox.DisplayMemberPath = nameof(AccentOption.Name);

        var languages = LocalizationManager.GetLanguageOptions();
        LanguageBox.ItemsSource = languages;
        LanguageBox.DisplayMemberPath = nameof(LanguageOption.Name);
        AboutLanguageBox.ItemsSource = languages;
        AboutLanguageBox.DisplayMemberPath = nameof(LanguageOption.Name);

        AccentColorBox.ItemsSource = GetAccentItems();

        LoadSettings();
        ShowTab("About");
        _initializing = false;
        SetBuiltInTools();
        // 默认选中外部实例
        InstanceTypeComboBox.SelectedIndex = 0;
        Storage.Changed += () => Dispatcher.BeginInvoke(LoadInstances);
        _instanceSearchTimer.Tick += (_, _) =>
        {
            _instanceSearchTimer.Stop();
            _instanceSearch = InstanceSearchBox.Text.Trim();
            ApplyInstanceFilter();
        };
        SettingsManager.Changed += () => Dispatcher.BeginInvoke(() =>
        {
            if (!_loaded)
            {
                return;
            }

            var latest = SettingsManager.LoadSettings();
            AskOnCloseCheck.IsChecked = latest.AskOnClose;
            CloseToTrayRadio.IsChecked = latest.CloseToTray;
            CloseExitRadio.IsChecked = !latest.CloseToTray;
        });
        LocalizationManager.LanguageChanged += () => Dispatcher.BeginInvoke(() =>
        {
            var items = GetAccentItems();
            var selectedHex = (AccentColorBox.SelectedItem as AccentOption)?.Hex;
            AccentColorBox.ItemsSource = items;
            AccentColorBox.SelectedItem = items.FirstOrDefault(a =>
                string.Equals(a.Hex, selectedHex, StringComparison.OrdinalIgnoreCase)) ?? items[0];
        });

        Loaded += (_, _) =>
        {
            _loaded = true;
            var panel = _currentTab switch
            {
                "About" => (FrameworkElement)AboutPanel,
                "System" => SystemPanel,
                "Instances" => InstancesPanel,
                _ => PersonalizationPanel,
            };
            AnimatePanelChildren(panel);
        };
    }

    private void PopulateFonts()
    {
        var defaultLabel = Application.Current?.TryFindResource("Settings_FontDefault") as string ?? "（默认）";
        var fonts = new List<object> { defaultLabel };
        fonts.AddRange(Fonts.SystemFontFamilies.OrderBy(f => f.Source, StringComparer.CurrentCulture));
        FontBox.ItemsSource = fonts;
    }

    private void LoadSettings()
    {
        var s = SettingsManager.LoadSettings();

        LightRadio.IsChecked = s.ThemeMode == "Light";
        DarkRadio.IsChecked = s.ThemeMode == "Dark";
        SystemRadio.IsChecked = s.ThemeMode == "System";
        CustomRadio.IsChecked = s.ThemeMode == "Custom";
        UpdateCustomPanelVisibility(s.ThemeMode);

        var accent = GetAccentItems().FirstOrDefault(a =>
            string.Equals(a.Hex, NormalizeHex6(s.ThemeColor), StringComparison.OrdinalIgnoreCase)) ?? GetAccentItems()[0];
        AccentColorBox.SelectedItem = accent;

        SchemeLightRadio.IsChecked = s.CustomScheme == "Light";
        SchemeDarkRadio.IsChecked = s.CustomScheme == "Dark";
        SchemeCustomRadio.IsChecked = s.CustomScheme == "Custom";
        UpdateFontColorRow(s.CustomScheme);

        ControlColorBox.Text = NormalizeHex6(s.CustomControlColor);
        UpdatePreview(ControlColorPreview, ControlColorBox.Text);

        FontColorBox.Text = NormalizeHex6(s.FontColor);
        UpdatePreview(FontColorPreview, FontColorBox.Text);

        BackgroundColorBox.Text = NormalizeHex6(s.BackgroundColor);
        UpdatePreview(BackgroundColorPreview, BackgroundColorBox.Text);

        SelectFont(FontBox, s.PageFontFamily);

        TitleBarOverlayCheck.IsChecked = s.TitleBarOverlay;
        TitleBarOpacitySlider.Value = Math.Clamp(s.TitleBarOverlayOpacity, 0, 100);
        TitleBarOpacitySlider.IsEnabled = s.TitleBarOverlay;
        TitleBarOpacityText.Text = $"{Math.Round(TitleBarOpacitySlider.Value)}%";

        PanelOpacitySlider.Value = Math.Clamp(s.PanelOpacity, 0, 100);
        PanelOpacityText.Text = $"{Math.Round(PanelOpacitySlider.Value)}%";

        SolidRadio.IsChecked = s.BackgroundMode == "Solid";
        ImageRadio.IsChecked = s.BackgroundMode == "Image";
        WallpaperPathBox.Text = s.WallpaperPath ?? string.Empty;

        // 任务栏（勾选=隐藏任务栏）
        TaskBarVisibleCheck.IsChecked = !s.TaskBarVisible;
        _taskBarItems.Clear();
        foreach (var item in s.TaskBarItems)
        {
            _taskBarItems.Add(item);
        }

        TaskBarItemList.ItemsSource = _taskBarItems;

        // 主页实例显示名称样式
        HomeLabelSystemRadio.IsChecked = s.HomeLabelStyle == "System";
        HomeLabelPersonalizedRadio.IsChecked = s.HomeLabelStyle != "System";

        // 语言
        var currentLanguage = LanguageBox.Items.Cast<LanguageOption>()
            .FirstOrDefault(l => string.Equals(l.Code, s.Language, StringComparison.OrdinalIgnoreCase))
            ?? LanguageBox.Items[0];
        LanguageBox.SelectedItem = currentLanguage;
        AboutLanguageBox.SelectedItem = currentLanguage;

        // 关闭行为
        CloseToTrayRadio.IsChecked = s.CloseToTray;
        CloseExitRadio.IsChecked = !s.CloseToTray;
        AskOnCloseCheck.IsChecked = s.AskOnClose;

        // 启动
        SkipStartPageCheck.IsChecked = s.SkipStartPage;
    }

    private void UpdateCustomPanelVisibility(string? mode)
    {
        CustomPanel.Visibility = mode == "Custom" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateFontColorRow(string? scheme)
    {
        FontColorRow.Visibility = string.Equals(scheme, "Custom", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    // ---------- 顶部导航 ----------

    private void BackButton_Click(object sender, RoutedEventArgs e) => GoHomeRequested?.Invoke();

    private void Tab_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string tab)
        {
            ShowTab(tab);
        }
    }

    private void ShowTab(string tab)
    {
        _currentTab = tab;
        var isInstances = tab == "Instances";

        // 切到其他分类时自动退出多选
        if (!isInstances)
        {
            ExitMultiSelect();
        }

        PersonalizationPanel.Visibility = tab == "Personalization" ? Visibility.Visible : Visibility.Collapsed;
        SystemPanel.Visibility = tab == "System" ? Visibility.Visible : Visibility.Collapsed;
        AboutPanel.Visibility = tab == "About" ? Visibility.Visible : Visibility.Collapsed;

        // 实例页使用独立固定布局（搜索固定/列表滚动/工具栏固定），其余走滚动设置页
        SettingsScroll.Visibility = isInstances ? Visibility.Collapsed : Visibility.Visible;
        InstancesPanel.Visibility = isInstances ? Visibility.Visible : Visibility.Collapsed;

        SetTab(AboutTab, tab == "About");
        SetTab(SystemTab, tab == "System");
        SetTab(InstancesTab, tab == "Instances");
        SetTab(PersonalizationTab, tab == "Personalization");

        // 通用进入动画：当前分类的卡片逐个向上滑动 + 淡入（窗口加载后播放，避免首次跳变）
        if (_loaded)
        {
            var panel = tab switch
            {
                "About" => (FrameworkElement)AboutPanel,
                "System" => SystemPanel,
                "Instances" => InstancesPanel,
                _ => PersonalizationPanel,
            };
            AnimatePanelChildren(panel);
        }

        if (tab == "Instances")
        {
            LoadInstances();
        }
    }

    private static void AnimatePanelChildren(FrameworkElement panel)
    {
        if (panel is not Panel container)
        {
            return;
        }

        var index = 0;
        foreach (UIElement child in container.Children)
        {
            Animations.SlideInUp(child, 22, 380, index * 60);
            index++;
            if (index >= 8)
            {
                break;
            }
        }
    }

    private static void SetTab(Button button, bool selected)
    {
        button.Background = selected
            ? (Brush)Application.Current.FindResource("ThemeColorSelected")
            : Brushes.Transparent;
    }

    // ---------- 任务栏 ----------

    private void TaskBarVisibleCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        // 勾选“隐藏任务栏”表示任务栏不可见
        SettingsManager.SaveTaskBarVisible(TaskBarVisibleCheck.IsChecked != true);
    }

    private void HomeLabelStyle_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        SettingsManager.SaveHomeLabelStyle(sender == HomeLabelSystemRadio ? "System" : "Personalized");
        ThemeManager.Refresh();
    }

    private void CloseBehavior_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        SettingsManager.SaveCloseToTray(CloseToTrayRadio.IsChecked == true);
    }

    private void AskOnCloseCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        SettingsManager.SaveAskOnClose(AskOnCloseCheck.IsChecked == true);
    }

    private void Restart_Click(object sender, RoutedEventArgs e) => App.Restart();

    private void ExitDirect_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    private void OpenDataDir_Click(object sender, RoutedEventArgs e)
    {
        var dir = AppPaths.DataDirectory;
        System.IO.Directory.CreateDirectory(dir);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir) { UseShellExecute = true });
    }

    private void GitHubLink_Click(object sender, RoutedEventArgs e)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "https://github.com/RimehueChimeball/himinn-workspace") { UseShellExecute = true });
    }

    /// <summary>导出数据备份（实例/设置/CLI 语句块/历史清单 → zip）。</summary>
    private void ExportData_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = Loc("About_ExportData"),
            Filter = "备份 (*.zip)|*.zip",
            FileName = $"HiminnWorkspace-备份-{DateTime.Now:yyyyMMdd-HHmm}.zip",
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            BackupService.Export(dialog.FileName);
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("About_ExportDone"));
        }
        catch (Exception ex)
        {
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), ex.Message);
        }
    }

    /// <summary>导入数据备份（覆盖现有实例/设置/CLI 语句块/历史清单）。</summary>
    private void ImportData_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc("About_ImportData"),
            Filter = "备份 (*.zip)|*.zip",
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        var confirmed = AppDialog.Show(Window.GetWindow(this), Loc("About_Name"),
            Loc("About_ImportConfirm"), DialogButtons.YesNo);
        if (!confirmed)
        {
            return;
        }

        try
        {
            BackupService.Import(dialog.FileName);
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("About_ImportDone"));
            LoadInstances();
        }
        catch (Exception ex)
        {
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), ex.Message);
        }
    }

    private void SkipStartPageCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        SettingsManager.SaveSkipStartPage(SkipStartPageCheck.IsChecked == true);
    }

    private void Language_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _updatingLanguage)
        {
            return;
        }

        if (sender is not ComboBox box || box.SelectedItem is not LanguageOption option)
        {
            return;
        }

        _updatingLanguage = true;
        try
        {
            SettingsManager.SaveLanguage(option.Code);
            LocalizationManager.LoadLanguage(option.Code);

            if (!ReferenceEquals(box, LanguageBox))
            {
                LanguageBox.SelectedItem = option;
            }

            if (!ReferenceEquals(box, AboutLanguageBox))
            {
                AboutLanguageBox.SelectedItem = option;
            }
        }
        finally
        {
            _updatingLanguage = false;
        }
    }

    // ---------- 实例管理 ----------

    private string _primaryFilter = "/*";
    private List<string> _filterTags = new();
    private readonly HashSet<string> _disabledChips = new();
    private string _instanceSearch = string.Empty;

    /// <summary>实例搜索防抖计时器（输入停顿 200ms 后过滤）。</summary>
    private readonly DispatcherTimer _instanceSearchTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private bool _typeFilterEnabled;
    private string _typeFilterExtension = string.Empty;
    private bool _multiSelect;

    private void LoadInstances()
    {
        _instanceItems.Clear();
        foreach (var saved in Storage.Load())
        {
            var missing = !System.IO.File.Exists(saved.ExecutablePath) &&
                          !System.IO.Directory.Exists(saved.ExecutablePath);
            var item = new AppItem
            {
                Name = AppImportService.NormalizeDisplayName(saved.Name, saved.SourcePath),
                ExecutablePath = saved.ExecutablePath,
                SourcePath = saved.SourcePath,
                PrimaryTag = saved.PrimaryTag,
                CustomIconPath = saved.CustomIconPath,
                CustomRunner = saved.CustomRunner,
                Extension = saved.Extension,
                TargetString = saved.TargetString,
                FileMissing = missing,
                ShowSaveAsCommand = missing && !string.IsNullOrWhiteSpace(saved.TargetString),
                ShowSelection = _multiSelect,
                Icon = null,
            };

            // 图标后台提取（避免加载时同步提取阻塞 UI）
            var iconPath = saved.ExecutablePath;
            var customIconPath = saved.CustomIconPath;
            _ = Task.Run(() =>
            {
                var icon = !string.IsNullOrWhiteSpace(customIconPath)
                    ? IconExtractor.GetCustomIcon(customIconPath) ?? IconExtractor.GetIcon(iconPath)
                    : IconExtractor.GetIcon(iconPath);
                if (icon is not null)
                {
                    Dispatcher.BeginInvoke(() => item.Icon = icon);
                }
            });
            foreach (var tag in saved.Tags)
            {
                item.Tags.Add(tag);
            }

            _instanceItems.Add(item);
        }

        BuildFilterBar();
        ApplyInstanceFilter();
    }

    private void SetBuiltInTools()
    {
        InstanceListBuiltIn.ItemsSource = new List<BuiltInTool>
        {
            new(Loc("Nav_Home"), "\uE80F", "Home"),
            new(Loc("Nav_Settings"), "\uE713", "Settings"),
            new(Loc("Instance_Cli"), "\uE756", "Cli"),
        };
    }

    private void BuildFilterBar()
    {
        var chips = new List<FilterChip>
        {
            new()
            {
                Key = "primary",
                Label = string.IsNullOrWhiteSpace(_primaryFilter) ? "/*" : _primaryFilter,
                Enabled = !_disabledChips.Contains("primary"),
            },
        };

        foreach (var tag in _filterTags)
        {
            chips.Add(new FilterChip
            {
                Key = "tag:" + tag,
                Label = tag,
                Enabled = !_disabledChips.Contains("tag:" + tag),
            });
        }

        FilterChipBar.ItemsSource = chips;
    }

    private void ApplyInstanceFilter()
    {
        IEnumerable<AppItem> items = _instanceItems;

        if (!string.IsNullOrWhiteSpace(_instanceSearch))
        {
            items = items.Where(i =>
                i.Name.Contains(_instanceSearch, StringComparison.OrdinalIgnoreCase) ||
                i.ExecutablePath.Contains(_instanceSearch, StringComparison.OrdinalIgnoreCase));
        }

        if (!_disabledChips.Contains("primary") && !string.Equals(_primaryFilter, "/*", StringComparison.Ordinal))
        {
            items = items.Where(i => MatchesPrimaryFilter(i.PrimaryTag, _primaryFilter));
        }

        foreach (var tag in _filterTags)
        {
            if (_disabledChips.Contains("tag:" + tag))
            {
                continue;
            }

            items = items.Where(i =>
                i.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase) ||
                SplitPath(i.PrimaryTag).Contains(tag, StringComparer.OrdinalIgnoreCase));
        }

        // 文件类型筛选：空 = 无后缀；填写 = 该后缀（.exe 或 exe 均可）
        if (_typeFilterEnabled)
        {
            var type = _typeFilterExtension.Trim().ToLowerInvariant();
            if (type.Length == 0)
            {
                items = items.Where(i => string.IsNullOrEmpty(i.Extension));
            }
            else
            {
                var normalized = type.StartsWith('.') ? type : "." + type;
                items = items.Where(i => string.Equals(i.Extension, normalized, StringComparison.OrdinalIgnoreCase));
            }
        }

        // 实例类型筛选：外部实例 / 内置工具 / 全部对象（下拉框）
        var mode = (InstanceTypeComboBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "External";
        var showExternal = mode != "BuiltIn";
        var showBuiltIn = mode != "External";

        InstanceList.ItemsSource = showExternal
            ? items.OrderBy(i => i.Name, StringComparer.CurrentCulture).ToList()
            : new List<AppItem>();
        BuiltInSeparator.Visibility = showBuiltIn ? Visibility.Visible : Visibility.Collapsed;
        InstanceListBuiltIn.Visibility = showBuiltIn ? Visibility.Visible : Visibility.Collapsed;
    }

    private void InstanceType_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        ApplyInstanceFilter();
    }

    private IEnumerable<AppItem> VisibleInstances() =>
        InstanceList.ItemsSource as IEnumerable<AppItem> ?? Enumerable.Empty<AppItem>();

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in VisibleInstances())
        {
            item.IsSelected = true;
        }
    }

    private void InvertSelection_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in VisibleInstances())
        {
            item.IsSelected = !item.IsSelected;
        }
    }

    private static List<string> SplitPath(string? primaryTag)
    {
        if (string.IsNullOrWhiteSpace(primaryTag))
        {
            return new List<string>();
        }

        var trimmed = primaryTag.Trim().TrimStart('/', '\\').TrimEnd('/', '\\');
        return trimmed.Length == 0
            ? new List<string>()
            : trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
    }

    private static bool MatchesPrimaryFilter(string? primaryTag, string pattern)
    {
        var segments = SplitPath(primaryTag);

        if (string.Equals(pattern, "/*", StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(pattern, "/", StringComparison.Ordinal))
        {
            return segments.Count == 0;
        }

        var isPrefix = pattern.EndsWith('*');
        var core = pattern.Trim('/').TrimEnd('*').Trim('/');
        var patternSegments = core.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();

        if (segments.Count < patternSegments.Count)
        {
            return false;
        }

        for (var i = 0; i < patternSegments.Count; i++)
        {
            if (!string.Equals(segments[i], patternSegments[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return isPrefix || segments.Count == patternSegments.Count;
    }

    private void FilterChip_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not FilterChip chip)
        {
            return;
        }

        if (!_disabledChips.Remove(chip.Key))
        {
            _disabledChips.Add(chip.Key);
        }

        BuildFilterBar();
        ApplyInstanceFilter();
    }

    private void InstanceSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        _instanceSearchTimer.Stop();
        _instanceSearchTimer.Start();
    }

    private void EditFilter_Click(object sender, RoutedEventArgs e)
    {
        var existing = _instanceItems
            .SelectMany(i => i.Tags)
            .Concat(_instanceItems.SelectMany(i => SplitPath(i.PrimaryTag)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var dialog = new FilterDialog(_primaryFilter, _filterTags, existing, _typeFilterEnabled, _typeFilterExtension)
        {
            Owner = Window.GetWindow(this),
        };
        if (dialog.ShowDialog() == true)
        {
            _primaryFilter = dialog.ResultPrimaryFilter;
            _filterTags = dialog.ResultTags;
            _typeFilterEnabled = dialog.ResultTypeEnabled;
            _typeFilterExtension = dialog.ResultTypeExtension;
            _disabledChips.Clear();
            BuildFilterBar();
            ApplyInstanceFilter();
        }
    }

    private void InstanceEditTags_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item)
        {
            return;
        }

        var existing = _instanceItems
            .SelectMany(i => i.Tags)
            .Concat(_instanceItems.SelectMany(i => SplitPath(i.PrimaryTag)))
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
            Storage.Save(_instanceItems);
            LoadInstances();
        }
    }

    private void InstanceEditDetails_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item)
        {
            return;
        }

        var dialog = new InstanceEditDialog(item.Name, item.ExecutablePath, item.CustomIconPath, item.CustomRunner)
        {
            Owner = Window.GetWindow(this),
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var path = dialog.ResultFilePath;
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var cleanupSources = new List<string>();
        var currentSource = item.SourcePath ?? item.ExecutablePath;
        if (System.IO.File.Exists(path) &&
            !string.Equals(path, currentSource, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(path, item.ExecutablePath, StringComparison.OrdinalIgnoreCase))
        {
            // 路径变更：导入（快捷方式/脚本复制到数据目录副本，exe 保持原路径）
            var import = AppImportService.Import(path);
            item.ExecutablePath = import.LaunchPath;
            item.SourcePath = import.SourcePath;
            item.Extension = import.Extension;
            if (import.Copied)
            {
                cleanupSources.Add(import.SourcePath);
            }
        }

        item.Name = string.IsNullOrWhiteSpace(dialog.ResultDisplayName)
            ? System.IO.Path.GetFileNameWithoutExtension(item.SourcePath ?? item.ExecutablePath)
            : dialog.ResultDisplayName;
        item.CustomIconPath = dialog.ResultUseCustomIcon && !string.IsNullOrWhiteSpace(dialog.ResultCustomIconPath)
            ? dialog.ResultCustomIconPath
            : null;
        item.CustomRunner = dialog.ResultCustomRunner;
        item.Icon = !string.IsNullOrWhiteSpace(item.CustomIconPath)
            ? IconExtractor.GetCustomIcon(item.CustomIconPath) ?? IconExtractor.GetIcon(item.ExecutablePath)
            : IconExtractor.GetIcon(item.ExecutablePath);

        Storage.Save(_instanceItems);
        LoadInstances();

        if (cleanupSources.Count > 0)
        {
            ShowImportCleanup(cleanupSources);
        }
    }

    private void AddInstance_Click(object sender, RoutedEventArgs e)
    {
        var menu = new AddInstanceMenuDialog { Owner = Window.GetWindow(this) };
        if (menu.ShowDialog() != true)
        {
            return;
        }

        switch (menu.Mode)
        {
            case AddInstanceMode.Single:
                OpenSingleAddDialog();
                break;
            case AddInstanceMode.Batch:
                OpenBatchAddDialog();
                break;
            case AddInstanceMode.List:
                OpenHistoryAddDialog();
                break;
            case AddInstanceMode.Cli:
                // 占位：计划打开特殊的 CLI 辅助窗口（当前先打开普通 CLI 辅助）
                CliRequested?.Invoke();
                break;
        }
    }

    /// <summary>导入历史清单：勾选条目批量添加为实例。</summary>
    private void OpenHistoryAddDialog()
    {
        var dialog = new InstanceHistoryDialog { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var skipped = new List<HistoryEntry>();
        var copiedSources = new List<string>();
        var addedAny = false;
        foreach (var entry in dialog.SelectedEntries)
        {
            if (TryImportHistoryEntry(entry, skipped, copiedSources))
            {
                addedAny = true;
            }
        }

        if (addedAny)
        {
            Storage.Save(_instanceItems);
            LoadInstances();
        }

        if (copiedSources.Count > 0)
        {
            ShowImportCleanup(copiedSources);
        }

        if (skipped.Count > 0)
        {
            AppDialog.Show(
                Window.GetWindow(this),
                Loc("History_Title"),
                string.Format(
                    Loc("History_ImportSkipped"),
                    string.Join("\n", skipped.Select(e => "  · " + e.Name + "  " + e.Path))));
        }
    }

    /// <summary>从清单导入单条条目；返回是否有条目被添加（跳过则不添加）。</summary>
    private bool TryImportHistoryEntry(HistoryEntry entry, List<HistoryEntry> skipped, List<string> copiedSources)
    {
        var sourcePath = entry.Path;
        var ext = string.IsNullOrWhiteSpace(entry.Type)
            ? System.IO.Path.GetExtension(sourcePath).ToLowerInvariant()
            : entry.Type;
        string? frozen = string.IsNullOrWhiteSpace(entry.TargetString) ? null : entry.TargetString;
        string launchPath;

        if (System.IO.File.Exists(sourcePath))
        {
            // 源文件仍在：导入（快捷方式/脚本复制副本）
            var import = AppImportService.Import(sourcePath);
            launchPath = import.LaunchPath;
            if (import.Copied)
            {
                copiedSources.Add(import.SourcePath);
            }
        }
        else if (AppImportService.TryGetCopy(sourcePath) is { } copy)
        {
            // 源文件已删除：用数据目录中的导入副本兜底
            launchPath = copy;
        }
        else if (System.IO.Directory.Exists(sourcePath))
        {
            launchPath = sourcePath;
        }
        else
        {
            // 旧数据兜底：非可执行目标且无固化字符串则跳过
            if (!Launcher.IsExecutableType(ext) && frozen is null)
            {
                skipped.Add(entry);
                return false;
            }

            launchPath = sourcePath;
        }

        var exists = System.IO.File.Exists(launchPath) || System.IO.Directory.Exists(launchPath);

        // 非可执行文件需要固化字符串：优先使用历史值，缺失时若文件仍在则现读
        if (frozen is null && exists && !Launcher.IsExecutableType(ext))
        {
            frozen = Launcher.ReadFrozenString(launchPath);
        }

        _instanceItems.Add(new AppItem
        {
            Name = string.IsNullOrWhiteSpace(entry.Name)
                ? System.IO.Path.GetFileNameWithoutExtension(sourcePath)
                : entry.Name,
            ExecutablePath = launchPath,
            SourcePath = sourcePath,
            Extension = ext,
            TargetString = frozen,
            FileMissing = !exists,
            Icon = IconExtractor.GetIcon(launchPath),
        });
        return true;
    }

    private void OpenSingleAddDialog()
    {
        var dialog = new InstanceEditDialog(string.Empty, string.Empty) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var path = dialog.ResultFilePath;
        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
        {
            return;
        }

        // 快捷方式/脚本复制到数据目录副本，exe 保持原路径
        var import = AppImportService.Import(path);
        var source = import.SourcePath;
        if (_instanceItems.Any(i => string.Equals(
                i.SourcePath ?? i.ExecutablePath, source, StringComparison.OrdinalIgnoreCase)))
        {
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("Instance_DuplicateHint"));
            return;
        }

        var customIcon = dialog.ResultUseCustomIcon && !string.IsNullOrWhiteSpace(dialog.ResultCustomIconPath)
            ? dialog.ResultCustomIconPath
            : null;
        var added = new AppItem
        {
            Name = string.IsNullOrWhiteSpace(dialog.ResultDisplayName)
                ? System.IO.Path.GetFileNameWithoutExtension(source)
                : dialog.ResultDisplayName,
            ExecutablePath = import.LaunchPath,
            SourcePath = source,
            Extension = import.Extension,
            CustomIconPath = customIcon,
            CustomRunner = dialog.ResultCustomRunner,
            Icon = !string.IsNullOrWhiteSpace(customIcon)
                ? IconExtractor.GetCustomIcon(customIcon) ?? IconExtractor.GetIcon(import.LaunchPath)
                : IconExtractor.GetIcon(import.LaunchPath),
        };
        _instanceItems.Add(added);
        InstanceHistory.Record(added.Name, added.Extension, source, null);

        Storage.Save(_instanceItems);
        LoadInstances();

        if (import.Copied)
        {
            ShowImportCleanup(new[] { source });
        }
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

    private void OpenBatchAddDialog()
    {
        var dialog = new BatchAddDialog { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var copiedSources = new List<string>();
        foreach (var file in dialog.ResultFiles)
        {
            if (!System.IO.File.Exists(file))
            {
                continue;
            }

            // 快捷方式/脚本复制到数据目录副本，exe 保持原路径
            var import = AppImportService.Import(file);
            var source = import.SourcePath;
            if (_instanceItems.Any(i => string.Equals(
                    i.SourcePath ?? i.ExecutablePath, source, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var added = new AppItem
            {
                Name = System.IO.Path.GetFileNameWithoutExtension(source),
                ExecutablePath = import.LaunchPath,
                SourcePath = source,
                Extension = import.Extension,
                CustomRunner = dialog.ResultRunner,
                Icon = IconExtractor.GetIcon(import.LaunchPath),
            };
            _instanceItems.Add(added);
            InstanceHistory.Record(added.Name, added.Extension, source, null);
            if (import.Copied)
            {
                copiedSources.Add(source);
            }
        }

        Storage.Save(_instanceItems);
        LoadInstances();

        if (copiedSources.Count > 0)
        {
            ShowImportCleanup(copiedSources);
        }
    }

    private void InstanceRemove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item)
        {
            return;
        }

        _instanceItems.Remove(item);
        Storage.Save(_instanceItems);
        LoadInstances();
    }

    /// <summary>
    /// 目标缺失但已有历史备份（固化字符串）时，把备份保存为 CLI 指令执行实例（需用户确认）。
    /// </summary>
    private void InstanceSaveAsCommand_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem item ||
            string.IsNullOrWhiteSpace(item.TargetString))
        {
            return;
        }

        var confirmed = AppDialog.Show(
            Window.GetWindow(this),
            Loc("About_Name"),
            string.Format(Loc("Instance_SaveAsCommandAsk"), item.TargetString),
            DialogButtons.YesNo);
        if (!confirmed)
        {
            return;
        }

        var data = CliStore.Load();
        data.Blocks.Add(new CliBlock
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = string.IsNullOrWhiteSpace(item.Name) ? Loc("Instance_Cli") : item.Name,
            Text = item.TargetString,
            PrefixSpaces = 0,
            SuffixSpaces = 0,
            Category = "默认",
        });
        CliStore.Save(data);
        AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("Instance_SaveAsCommandDone"));
    }

    // ---------- 多选批量操作 ----------

    private void MultiSelect_Click(object sender, RoutedEventArgs e)
    {
        _multiSelect = !_multiSelect;
        if (_multiSelect)
        {
            BatchBar.Visibility = Visibility.Visible;
            Animations.FadeIn(BatchBar, 200);
        }
        else
        {
            Animations.FadeOut(BatchBar, 150, () =>
            {
                if (!_multiSelect)
                {
                    BatchBar.Visibility = Visibility.Collapsed;
                }
            });
        }

        LoadInstances();
    }

    /// <summary>退出多选模式（切页/离开设置页时调用）。</summary>
    public void ExitMultiSelect()
    {
        if (!_multiSelect)
        {
            return;
        }

        _multiSelect = false;
        BatchBar.Visibility = Visibility.Collapsed;
        LoadInstances();
    }

    private List<AppItem> SelectedItems => _instanceItems.Where(i => i.IsSelected).ToList();

    private bool EnsureSelection()
    {
        if (SelectedItems.Count > 0)
        {
            return true;
        }

        AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("Instance_SelectHint"));
        return false;
    }

    private void BatchDelete_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        foreach (var item in SelectedItems)
        {
            _instanceItems.Remove(item);
        }

        Storage.Save(_instanceItems);
        LoadInstances();
    }

    private void ToggleSelection_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is AppItem item)
        {
            item.IsSelected = !item.IsSelected;
        }
    }

    private void BatchAddTag_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        var dialog = new InputDialog(string.Empty, Loc("Instance_TagHint")) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var tag = dialog.InputText.Trim();
        if (!TagRules.IsValid(tag))
        {
            return;
        }

        foreach (var item in SelectedItems)
        {
            if (!item.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                item.Tags.Add(tag);
            }
        }

        Storage.Save(_instanceItems);
        LoadInstances();
    }

    private void BatchRemoveTag_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        var dialog = new InputDialog(string.Empty, Loc("Instance_TagHint")) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var tag = dialog.InputText.Trim();
        if (string.IsNullOrEmpty(tag))
        {
            return;
        }

        foreach (var item in SelectedItems)
        {
            item.Tags.Remove(tag);
        }

        Storage.Save(_instanceItems);
        LoadInstances();
    }

    private void BatchSetRunner_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        var dialog = new InputDialog(string.Empty) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var runner = string.IsNullOrWhiteSpace(dialog.InputText) ? null : dialog.InputText.Trim();
        foreach (var item in SelectedItems)
        {
            item.CustomRunner = runner;
        }

        Storage.Save(_instanceItems);
        LoadInstances();
    }

    private void BatchSetPrimary_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection())
        {
            return;
        }

        var dialog = new InputDialog(string.Empty) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var text = dialog.InputText.Trim();
        var primary = string.IsNullOrWhiteSpace(text) || text is "/" or "\\"
            ? null
            : "/" + text.Trim('/', '\\').Replace('\\', '/');

        foreach (var item in SelectedItems)
        {
            item.PrimaryTag = primary;
        }

        Storage.Save(_instanceItems);
        LoadInstances();
    }

    private void DeleteTaskBarItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not TaskBarItem item)
        {
            return;
        }

        // 主页按钮常驻，不允许删除
        if (string.Equals(item.Page, "Home", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var existing = _taskBarItems.FirstOrDefault(i => i.Id == item.Id);
        if (existing is not null)
        {
            _taskBarItems.Remove(existing);
        }

        SettingsManager.SaveTaskBarItems(_taskBarItems.ToList());
    }

    private void AddTaskBarItem_Click(object sender, RoutedEventArgs e)
    {
        var title = NewTaskBarTitleBox.Text.Trim();
        if (string.IsNullOrEmpty(title))
        {
            return;
        }

        _taskBarItems.Add(new TaskBarItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = title,
            Icon = "\uE8B7",
            Page = string.Empty,
        });

        NewTaskBarTitleBox.Clear();
        SettingsManager.SaveTaskBarItems(_taskBarItems.ToList());
    }

    private void AddTaskBarApp_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add App",
            Filter = "应用 (*.exe;*.lnk;*.url)|*.exe;*.lnk;*.url",
            Multiselect = false,
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        var path = dialog.FileName;
        _taskBarItems.Add(new TaskBarItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = System.IO.Path.GetFileNameWithoutExtension(path),
            Icon = "\uE8B7",
            Page = string.Empty,
            ExecutablePath = path,
        });

        SettingsManager.SaveTaskBarItems(_taskBarItems.ToList());
    }

    // ---------- 任务栏拖动排序 ----------

    private TaskBarItem? _draggingTaskBarItem;
    private FrameworkElement? _dragFloating;

    private void TaskBarDragHandle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TaskBarItem item)
        {
            _draggingTaskBarItem = item;
            (sender as UIElement)?.CaptureMouse();

            // 源行变淡，指示正在拖动
            if ((sender as FrameworkElement)?.Parent is FrameworkElement row)
            {
                row.Opacity = 0.4;
            }

            // 跟随光标的浮动副本（图标 + 名称，淡入）
            var background = Application.Current?.TryFindResource("CardBg") as Brush ?? Brushes.White;
            var borderBrush = Application.Current?.TryFindResource("CardBorder") as Brush ?? Brushes.Gray;
            var iconText = string.IsNullOrWhiteSpace(item.Icon) ? "\uE8B7" : item.Icon;
            var floating = new Border
            {
                Background = background,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 12, 5),
                Opacity = 0,
                IsHitTestVisible = false,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = iconText,
                            FontFamily = new FontFamily("Segoe MDL2 Assets"),
                            FontSize = 14,
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                        new TextBlock
                        {
                            Text = item.Title,
                            FontSize = 12,
                            Margin = new Thickness(8, 0, 0, 0),
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                    },
                },
            };
            DragLayer.Children.Add(floating);
            _dragFloating = floating;
            Animations.FadeIn(floating, 120);
            UpdateDragFloating(e.GetPosition(DragLayer));
        }
    }

    private void UpdateDragFloating(Point position)
    {
        if (_dragFloating is null)
        {
            return;
        }

        Canvas.SetLeft(_dragFloating, position.X + 14);
        Canvas.SetTop(_dragFloating, position.Y - 10);
    }

    private void TaskBarDragHandle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_draggingTaskBarItem is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        // 拖动期间列表保持不动，只有浮动副本跟随，松手后再重排
        UpdateDragFloating(e.GetPosition(DragLayer));
    }

    private void TaskBarDragHandle_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggingTaskBarItem is null)
        {
            return;
        }

        (sender as UIElement)?.ReleaseMouseCapture();

        var position = e.GetPosition(TaskBarItemList);
        var targetIndex = FindTaskBarTargetIndex(position.Y);
        var currentIndex = _taskBarItems.IndexOf(_draggingTaskBarItem);
        if (targetIndex >= 0 && currentIndex >= 0 && targetIndex != currentIndex)
        {
            _taskBarItems.Move(currentIndex, targetIndex);
        }

        if ((sender as FrameworkElement)?.Parent is FrameworkElement row)
        {
            row.Opacity = 1.0;
        }

        if (_dragFloating is not null)
        {
            var floating = _dragFloating;
            _dragFloating = null;
            Animations.FadeOut(floating, 120, () => DragLayer.Children.Remove(floating));
        }

        _draggingTaskBarItem = null;
        SettingsManager.SaveTaskBarItems(_taskBarItems.ToList());
    }

    private int FindTaskBarTargetIndex(double y)
    {
        for (var i = 0; i < _taskBarItems.Count; i++)
        {
            if (TaskBarItemList.ItemContainerGenerator.ContainerFromItem(_taskBarItems[i]) is FrameworkElement container)
            {
                var top = container.TranslatePoint(new Point(0, 0), TaskBarItemList).Y;
                if (y < top + container.ActualHeight / 2)
                {
                    return i;
                }
            }
        }

        return _taskBarItems.Count - 1;
    }

    // ---------- 自定义模式方案 ----------

    private void SaveScheme_Click(object sender, RoutedEventArgs e)
    {
        // 保存在设置文件同目录的 schemes 文件夹中，文件名为时间戳
        var directory = SettingsManager.GetSchemesDirectory();
        var path = System.IO.Path.Combine(directory, $"自定义方案-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        SettingsManager.SaveSchemeFile(path, SettingsManager.LoadSettings());
        AppDialog.Show(Window.GetWindow(this), Loc("Dialog_SaveSuccess"), string.Format(Loc("Dialog_SchemeSaved"), path));
    }

    private void ImportScheme_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "导入自定义模式方案",
            Filter = "方案文件|*.json",
            InitialDirectory = SettingsManager.GetSchemesDirectory(),
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        var scheme = SettingsManager.LoadSchemeFile(dialog.FileName);
        if (scheme is null)
        {
            return;
        }

        SettingsManager.ApplySettings(scheme);
        ThemeManager.Refresh();

        _initializing = true;
        LoadSettings();
        ShowTab(_currentTab);
        _initializing = false;
    }

    private void OpenSchemesFolder_Click(object sender, RoutedEventArgs e)
    {
        System.Diagnostics.Process.Start("explorer.exe", SettingsManager.GetSchemesDirectory());
    }

    // ---------- 主题模式 ----------

    private void ThemeMode_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        var mode = sender == LightRadio ? "Light"
            : sender == DarkRadio ? "Dark"
            : sender == SystemRadio ? "System"
            : "Custom";

        SettingsManager.SaveThemeMode(mode);
        ThemeManager.ApplyThemeMode(mode);
        UpdateCustomPanelVisibility(mode);
    }

    // ---------- 主题色 ----------

    private void AccentColorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || AccentColorBox.SelectedItem is not AccentOption option)
        {
            return;
        }

        SettingsManager.SaveThemeColor(option.Hex);
        ThemeManager.Refresh();
    }

    // ---------- 自定义模式 ----------

    private void CustomScheme_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        var scheme = sender == SchemeLightRadio ? "Light"
            : sender == SchemeDarkRadio ? "Dark"
            : "Custom";

        SettingsManager.SaveCustomScheme(scheme);
        UpdateFontColorRow(scheme);
        ThemeManager.Refresh();
    }

    private void ControlColorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        var hex = ParseHex6(ControlColorBox.Text);
        UpdatePreview(ControlColorPreview, hex ?? ControlColorBox.Text);
        if (hex is not null)
        {
            SettingsManager.SaveCustomControlColor(hex);
            ThemeManager.Refresh();
        }
    }

    private void ResetControlColor_Click(object sender, RoutedEventArgs e)
    {
        SettingsManager.SaveCustomControlColor(AppDefaults.CustomControlColor);
        ControlColorBox.Text = NormalizeHex6(AppDefaults.CustomControlColor);
    }

    private void FontColorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        var hex = ParseHex6(FontColorBox.Text);
        UpdatePreview(FontColorPreview, hex ?? FontColorBox.Text);
        if (hex is not null)
        {
            SettingsManager.SaveFontColor(hex);
            ThemeManager.Refresh();
        }
    }

    private void ResetFontColor_Click(object sender, RoutedEventArgs e)
    {
        SettingsManager.SaveFontColor(AppDefaults.FontColor);
        FontColorBox.Text = NormalizeHex6(AppDefaults.FontColor);
    }

    private void FontBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        var name = FontBox.SelectedItem is FontFamily font ? font.Source : string.Empty;
        SettingsManager.SavePageFontFamily(name);
    }

    private void TitleBarOverlayCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        var enabled = TitleBarOverlayCheck.IsChecked == true;
        TitleBarOpacitySlider.IsEnabled = enabled;
        SettingsManager.SaveTitleBarOverlay(enabled);
    }

    private void TitleBarOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing)
        {
            return;
        }

        TitleBarOpacityText.Text = $"{Math.Round(e.NewValue)}%";
        SettingsManager.SaveTitleBarOverlayOpacity(e.NewValue);
    }

    private void PanelOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing)
        {
            return;
        }

        PanelOpacityText.Text = $"{Math.Round(e.NewValue)}%";
        SettingsManager.SavePanelOpacity(e.NewValue);
        ThemeManager.Refresh();
    }

    private void BackgroundMode_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        SettingsManager.SaveBackgroundMode(sender == ImageRadio ? "Image" : "Solid");
    }

    private void BackgroundColorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        var hex = ParseHex6(BackgroundColorBox.Text);
        UpdatePreview(BackgroundColorPreview, hex ?? BackgroundColorBox.Text);
        if (hex is not null)
        {
            SettingsManager.SaveBackgroundColor(hex);
        }
    }

    private void ResetBackgroundColor_Click(object sender, RoutedEventArgs e)
    {
        SettingsManager.SaveBackgroundColor(AppDefaults.BackgroundColor);
        BackgroundColorBox.Text = NormalizeHex6(AppDefaults.BackgroundColor);
    }

    private void BrowseWallpaper_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择背景图片",
            Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.webp",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            WallpaperPathBox.Text = dialog.FileName;
            SettingsManager.SaveWallpaperPath(dialog.FileName);
            ImageRadio.IsChecked = true;
        }
    }

    // ---------- 工具 ----------

    private static string NormalizeHex6(string? value)
    {
        var hex = ParseHex6(value);
        return hex ?? "#FFFFFF";
    }

    /// <summary>统一解析为 #RRGGBB（忽略透明度，兼容 8 位输入）。</summary>
    private static string? ParseHex6(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var hex = value.Trim().TrimStart('#');
        if (hex.Length == 8)
        {
            hex = hex[2..];
        }

        if (hex.Length != 6 || !int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out _))
        {
            return null;
        }

        return "#" + hex.ToUpperInvariant();
    }

    private static void UpdatePreview(Border preview, string? text)
    {
        var hex = ParseHex6(text);
        if (hex is null)
        {
            preview.Background = Brushes.Transparent;
            return;
        }

        try
        {
            preview.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }
        catch
        {
            preview.Background = Brushes.Transparent;
        }
    }

    private static void SelectFont(ComboBox box, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            box.SelectedIndex = 0;
            return;
        }

        var match = box.Items.Cast<object>()
            .OfType<FontFamily>()
            .FirstOrDefault(f => string.Equals(f.Source, name, StringComparison.OrdinalIgnoreCase));

        box.SelectedItem = match ?? box.Items[0];
    }
}
