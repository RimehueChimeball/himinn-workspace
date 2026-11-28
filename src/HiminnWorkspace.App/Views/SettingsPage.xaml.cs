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
    private readonly ObservableCollection<AppItem> _customItems = new();
    private readonly ObservableCollection<AppItem> _systemItems = new();
    private readonly ObservableCollection<TaskBarItem> _taskBarItems = new();

    /// <summary>预设快捷入口（任务栏按钮 / 系统实例共用）。</summary>
    private static List<PresetEntry> GetPresets() => new()
    {
        new("computer", Loc("Instance_Preset_Computer"), "\uE7F4", null, "shell:MyComputerFolder"),
        new("controlpanel", Loc("Instance_Preset_ControlPanel"), "\uE713", null, "shell:ControlPanelFolder"),
        new("recyclebin", Loc("Instance_Preset_RecycleBin"), "\uE74D", null, "shell:RecycleBinFolder"),
        new("settings", Loc("Instance_Preset_Settings"), "\uE713", "Settings", null),
    };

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

        // 启动与快捷
        AutoStartCheck.IsChecked = AutoStartHelper.IsEnabled();
        HotkeyBox.Text = s.Hotkey ?? string.Empty;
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

    /// <summary>打开项目官网。</summary>
    private void Website_Click(object sender, RoutedEventArgs e)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "https://suzuyukicorridor.pages.dev/works/himinn-workspace/") { UseShellExecute = true });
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

    private void AutoStartCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        AutoStartHelper.SetEnabled(AutoStartCheck.IsChecked == true);
    }

    /// <summary>热键输入：监听按键组合自动填入（无需手输）。</summary>
    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return; // 只按下修饰键，等待主键
        }

        if (key is Key.Back or Key.Delete)
        {
            HotkeyBox.Text = string.Empty;
            return;
        }

        if (key is Key.Tab or Key.Escape)
        {
            return;
        }

        var parts = new List<string>();
        var modifiers = Keyboard.Modifiers;
        if (modifiers.HasFlag(ModifierKeys.Control))
        {
            parts.Add("Ctrl");
        }

        if (modifiers.HasFlag(ModifierKeys.Alt))
        {
            parts.Add("Alt");
        }

        if (modifiers.HasFlag(ModifierKeys.Shift))
        {
            parts.Add("Shift");
        }

        if (modifiers.HasFlag(ModifierKeys.Windows))
        {
            parts.Add("Win");
        }

        var keyName = KeyToName(key);
        if (keyName is null)
        {
            return;
        }

        parts.Add(keyName);
        HotkeyBox.Text = string.Join("+", parts);
    }

    /// <summary>把按键转换为热键字符串中的名称（字母/数字/F1-F24）。</summary>
    private static string? KeyToName(Key key)
    {
        if (key >= Key.A && key <= Key.Z)
        {
            return key.ToString();
        }

        if (key >= Key.D0 && key <= Key.D9)
        {
            return ((char)('0' + (key - Key.D0))).ToString();
        }

        if (key >= Key.F1 && key <= Key.F24)
        {
            return key.ToString();
        }

        return null;
    }

    private void HotkeyApply_Click(object sender, RoutedEventArgs e)
    {
        var text = HotkeyBox.Text.Trim();
        if (text.Length > 0 && !HotkeyHelper.TryParse(text, out _, out _))
        {
            AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("Settings_HotkeyInvalid"));
            return;
        }

        SettingsManager.SaveHotkey(text);
        AppDialog.Show(Window.GetWindow(this), Loc("About_Name"), Loc("Settings_HotkeyApplied"));
    }

    private void CreateDesktopShortcut_Click(object sender, RoutedEventArgs e) =>
        ShowShortcutResult(ShortcutCreator.CreateDesktop());

    private void CreateStartMenuShortcut_Click(object sender, RoutedEventArgs e) =>
        ShowShortcutResult(ShortcutCreator.CreateStartMenu());

    private void PinTaskBar_Click(object sender, RoutedEventArgs e)
    {
        var pinned = ShortcutCreator.TryPinToTaskBar();
        AppDialog.Show(Window.GetWindow(this), Loc("About_Name"),
            pinned ? Loc("Settings_PinTaskBarDone") : Loc("Settings_ShortcutCreateFailed"));
    }

    private void ShowShortcutResult(string? path)
    {
        AppDialog.Show(Window.GetWindow(this), Loc("About_Name"),
            string.IsNullOrWhiteSpace(path)
                ? Loc("Settings_ShortcutCreateFailed")
                : string.Format(Loc("Settings_ShortcutCreated"), path));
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

    /// <summary>添加指定快捷入口到任务栏（设置/此电脑/控制面板/回收站）。</summary>
    private void AddTaskBarPreset_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PresetSelectDialog(Loc("Preset_TaskBarTitle"), GetPresets()) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true || dialog.Selected is not { } preset)
        {
            return;
        }

        if (_taskBarItems.Any(i => string.Equals(i.Id, "preset_" + preset.Key, StringComparison.OrdinalIgnoreCase)))
        {
            return; // 已存在
        }

        _taskBarItems.Add(new TaskBarItem
        {
            Id = "preset_" + preset.Key,
            Title = preset.Name,
            Icon = preset.Glyph,
            Page = preset.Page ?? string.Empty,
            ExecutablePath = preset.ShellPath ?? string.Empty,
        });

        SettingsManager.SaveTaskBarItems(_taskBarItems.ToList());
    }

    /// <summary>添加系统入口到实例（此电脑/控制面板/回收站，主页可见）。</summary>
    private void AddSystemEntry_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PresetSelectDialog(
            Loc("Preset_SystemTitle"),
            GetPresets().Where(p => !string.IsNullOrWhiteSpace(p.ShellPath)).ToList())
        {
            Owner = Window.GetWindow(this),
        };
        if (dialog.ShowDialog() != true || dialog.Selected is not { } preset)
        {
            return;
        }

        if (_systemItems.Any(i => string.Equals(i.ExecutablePath, preset.ShellPath, StringComparison.OrdinalIgnoreCase)) ||
            _instanceItems.Any(i => string.Equals(i.ExecutablePath, preset.ShellPath, StringComparison.OrdinalIgnoreCase)))
        {
            return; // 已存在
        }

        Storage.Append(new Storage.SavedApp
        {
            Name = preset.Name,
            ExecutablePath = preset.ShellPath!,
            Extension = "system",
        });
        LoadInstances();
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
            // 复制到数据目录：原图丢失/删除时仍可用副本兜底
            var stored = WallpaperHelper.Import(dialog.FileName);
            WallpaperPathBox.Text = stored;
            SettingsManager.SaveWallpaperPath(stored);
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
