using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using HiminnWorkspace.App.Dialogs;
using HiminnWorkspace.App.Helpers;
using HiminnWorkspace.App.Services;
using WinForms = System.Windows.Forms;

namespace HiminnWorkspace.App;

/// <summary>任务栏按钮视图模型。</summary>
public sealed class NavItemViewModel : INotifyPropertyChanged
{
    public string Title { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public string Page { get; init; } = string.Empty;
    public string ExecutablePath { get; init; } = string.Empty;

    private bool _isSelected;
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

public partial class MainWindow : Window
{
    private const int GWL_STYLE = -16;
    private const int WS_CAPTION = 0x00C00000;
    private const int WS_SYSMENU = 0x00080000;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly ObservableCollection<NavItemViewModel> _navItems = new();
    private string _currentPage = "Home";
    private bool _settingsTempVisible;
    private bool _cliTempVisible;
    private readonly System.Collections.Generic.Dictionary<string, bool> _cliCategoryExpanded =
        new(StringComparer.OrdinalIgnoreCase);
    private WinForms.NotifyIcon? _trayIcon;
    private bool _exiting;
    private bool _startActive;

    public MainWindow()
    {
        InitializeComponent();

        var chrome = new WindowChrome
        {
            CornerRadius = new CornerRadius(0),
            GlassFrameThickness = new Thickness(0),
            CaptionHeight = 40,
            ResizeBorderThickness = new Thickness(8),
            UseAeroCaptionButtons = false,
        };
        WindowChrome.SetWindowChrome(this, chrome);
        WindowChrome.SetIsHitTestVisibleInChrome(HomeButton, true);
        WindowChrome.SetIsHitTestVisibleInChrome(SettingsButton, true);
        WindowChrome.SetIsHitTestVisibleInChrome(MinimizeButton, true);
        WindowChrome.SetIsHitTestVisibleInChrome(MaximizeButton, true);
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);

        NavItems.ItemsSource = _navItems;
        SettingsView.GoHomeRequested += OnSettingsGoHome;
        SettingsView.CliRequested += OpenCli;

        StateChanged += OnWindowStateChanged;
        SettingsManager.Changed += () => Dispatcher.BeginInvoke(ApplyAppearance);
        ThemeManager.ThemeChanged += () => Dispatcher.BeginInvoke(ApplyAppearance);
        LocalizationManager.LanguageChanged += () => Dispatcher.BeginInvoke(RefreshTaskBar);
        PreviewKeyDown += OnPreviewKeyDown;

        Loaded += (_, _) =>
        {
            ApplyAppearance();
            RefreshTaskBar();
            ShowPage(0);

            var settings = SettingsManager.LoadSettings();
            if (!settings.SkipStartPage)
            {
                _startActive = true;
                StartView.Visibility = Visibility.Visible;
                // 开始页全屏观感：隐藏标题栏与侧边任务栏
                TitleBarBorder.Visibility = Visibility.Collapsed;
                NavBorder.Visibility = Visibility.Collapsed;
            }
        };

        StartView.EnterRequested += () =>
        {
            _startActive = false;
            StartView.Visibility = Visibility.Collapsed;
            TitleBarBorder.Visibility = Visibility.Visible;
            RefreshTaskBar();
            HomeView.PlayIntroAnimation();
        };

        CreateTrayIcon();
    }

    /// <summary>创建托盘图标（右键菜单：打开/退出；双击打开）。</summary>
    private void CreateTrayIcon()
    {
        try
        {
            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? string.Empty),
                Visible = true,
                Text = "希敏工作空间",
            };

            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("打开", null, (_, _) => ShowFromTray());
            menu.Items.Add("退出", null, (_, _) => ExitFromTray());
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.MouseClick += (_, e) =>
            {
                // 左键与右键效果相同：弹出菜单
                if (e.Button == WinForms.MouseButtons.Left)
                {
                    _trayIcon.ContextMenuStrip?.Show(WinForms.Cursor.Position);
                }
            };
        }
        catch
        {
            // 托盘创建失败不影响主窗口使用
        }
    }

    /// <summary>显示主窗口并激活（托盘/单实例共用）。</summary>
    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitFromTray()
    {
        _exiting = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        Close();
    }

    /// <summary>关闭窗口：按设置隐藏到托盘/直接退出；可选弹窗询问。</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (_exiting)
        {
            base.OnClosing(e);
            return;
        }

        var settings = SettingsManager.LoadSettings();
        var closeToTray = settings.CloseToTray;

        if (settings.AskOnClose)
        {
            var dialog = new CloseConfirmDialog(settings.AskOnClose) { Owner = this };
            if (dialog.ShowDialog() != true)
            {
                // 取消：不关闭
                e.Cancel = true;
                base.OnClosing(e);
                return;
            }

            SettingsManager.SaveAskOnClose(dialog.ResultAskOnClose);

            if (dialog.ResultAction == CloseAction.Exit)
            {
                _exiting = true;
                _trayIcon?.Dispose();
                _trayIcon = null;
            }
            else
            {
                e.Cancel = true;
                Hide();
            }

            base.OnClosing(e);
            return;
        }

        if (closeToTray)
        {
            e.Cancel = true;
            Hide();
        }
        else
        {
            _exiting = true;
            _trayIcon?.Dispose();
            _trayIcon = null;
        }

        base.OnClosing(e);
    }

    /// <summary>恢复 WS_CAPTION/SYSMENU（DWM 最大化/最小化动画需要）并设置 Windows 11 系统圆角。</summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        try
        {
            var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            style |= WS_CAPTION | WS_SYSMENU;
            SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
        }
        catch
        {
            // 忽略
        }

        try
        {
            var preference = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
        catch
        {
            // 忽略
        }
    }

    /// <summary>应用背景层、内容区蒙层、标题栏配色与字体，并刷新任务栏。</summary>
    private void ApplyAppearance()
    {
        var settings = SettingsManager.LoadSettings();
        var custom = string.Equals(settings.ThemeMode, "Custom", StringComparison.OrdinalIgnoreCase);

        var useImage = custom &&
                       string.Equals(settings.BackgroundMode, "Image", StringComparison.OrdinalIgnoreCase) &&
                       !string.IsNullOrWhiteSpace(settings.WallpaperPath) &&
                       File.Exists(settings.WallpaperPath);

        if (useImage)
        {
            try
            {
                BackgroundImage.Source = new BitmapImage(new Uri(settings.WallpaperPath));
                BackgroundColorLayer.Background = Brushes.Transparent;
            }
            catch
            {
                BackgroundImage.Source = null;
                BackgroundColorLayer.Background = GetWindowBg();
            }
        }
        else
        {
            BackgroundImage.Source = null;
            BackgroundColorLayer.Background = custom
                ? new SolidColorBrush(ThemeManager.ParseColor(settings.BackgroundColor, Color.FromRgb(0xF3, 0xF3, 0xF3)))
                : GetWindowBg();
        }

        var light = IsCurrentLight(settings);
        if (custom)
        {
            ContentOverlay.Background = Brushes.Transparent;
        }
        else if (useImage)
        {
            ContentOverlay.Background = new SolidColorBrush(
                light ? Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x80, 0x00, 0x00, 0x00));
        }
        else
        {
            ContentOverlay.Background = Brushes.Transparent;
        }

        if (custom)
        {
            var themeColor = ThemeManager.ParseColor(settings.ThemeColor, Color.FromRgb(0x6D, 0xBB, 0xFF));
            if (settings.TitleBarOverlay && settings.TitleBarOverlayOpacity > 0)
            {
                var alpha = (byte)Math.Round(Math.Clamp(settings.TitleBarOverlayOpacity, 0, 100) / 100.0 * 255);
                TitleBarBorder.Background = new SolidColorBrush(
                    Color.FromArgb(alpha, themeColor.R, themeColor.G, themeColor.B));
            }
            else
            {
                TitleBarBorder.Background = Brushes.Transparent;
            }
        }
        else
        {
            TitleBarBorder.ClearValue(BackgroundProperty);
        }

        var pageFont = string.IsNullOrWhiteSpace(settings.PageFontFamily)
            ? new FontFamily("Segoe UI, Microsoft YaHei")
            : new FontFamily(settings.PageFontFamily);

        if (Application.Current is not null)
        {
            Application.Current.Resources["DefaultFontFamily"] = pageFont;
        }

        FontFamily = pageFont;
        TitleLabel.FontFamily = pageFont;

        StartView.ApplyBackground(useImage ? settings.WallpaperPath : null, GetWindowBg());

        RefreshTaskBar();
    }

    /// <summary>按设置刷新任务栏按钮与显隐（显示时向右滑出、隐藏时向左滑出）。</summary>
    private void RefreshTaskBar()
    {
        var settings = SettingsManager.LoadSettings();

        if (_startActive)
        {
            // 开始页期间任务栏保持隐藏，避免遮挡告示按钮
            NavBorder.Visibility = Visibility.Collapsed;
        }
        else if (settings.TaskBarVisible)
        {
            if (NavBorder.Visibility != Visibility.Visible)
            {
                NavBorder.Visibility = Visibility.Visible;
                NavBorder.Opacity = 0;
                var transform = new TranslateTransform(-76, 0);
                NavBorder.RenderTransform = transform;
                transform.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(-76, 0, TimeSpan.FromMilliseconds(240))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    });
                NavBorder.BeginAnimation(OpacityProperty,
                    new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)));
            }
        }
        else if (NavBorder.Visibility == Visibility.Visible)
        {
            var transform = NavBorder.RenderTransform as TranslateTransform ?? new TranslateTransform();
            NavBorder.RenderTransform = transform;
            var slide = new DoubleAnimation(0, -76, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
            };
            slide.Completed += (_, _) =>
            {
                if (!SettingsManager.LoadSettings().TaskBarVisible)
                {
                    NavBorder.Visibility = Visibility.Collapsed;
                }
            };
            transform.BeginAnimation(TranslateTransform.XProperty, slide);
            NavBorder.BeginAnimation(OpacityProperty,
                new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220)));
        }

        // 固定按钮 + 当前打开页面的临时按钮（设置页未固定到任务栏时动态出现）
        var items = new List<TaskBarItem>(settings.TaskBarItems);
        if (_settingsTempVisible &&
            !items.Any(i => string.Equals(i.Page, "Settings", StringComparison.OrdinalIgnoreCase)))
        {
            items.Add(new TaskBarItem
            {
                Id = "__temp_settings",
                Title = "设置",
                Icon = "\uE713",
                Page = "Settings",
            });
        }

        // CLI 辅助临时按钮（打开时生成，点叉剔除）
        if (_cliTempVisible &&
            !items.Any(i => string.Equals(i.Page, "Cli", StringComparison.OrdinalIgnoreCase)))
        {
            items.Add(new TaskBarItem
            {
                Id = "__cli",
                Title = Loc("Instance_Cli"),
                Icon = "\uE756",
                Page = "Cli",
            });
        }

        _navItems.Clear();
        foreach (var item in items)
        {
            var title = item.Page switch
            {
                "Home" => Loc("Nav_Home"),
                "Settings" => Loc("Nav_Settings"),
                _ => item.Title,
            };

            _navItems.Add(new NavItemViewModel
            {
                Title = title,
                Icon = string.IsNullOrWhiteSpace(item.Icon) ? "\uE8B7" : item.Icon,
                Page = item.Page,
                ExecutablePath = item.ExecutablePath,
                IsSelected = string.Equals(item.Page,
                    CliOverlay.Visibility == Visibility.Visible ? "Cli" : _currentPage,
                    StringComparison.OrdinalIgnoreCase),
            });
        }

        // 通用动画：任务栏按钮整体刷新
        Animations.SlideInUp(NavItems, 12, 260);
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    private static Brush GetWindowBg()
    {
        return (Brush?)Application.Current?.TryFindResource("WindowBg") ?? Brushes.White;
    }

    private static bool IsCurrentLight(UserSettings settings)
    {
        return settings.ThemeMode switch
        {
            "Light" => true,
            "Dark" => false,
            "Custom" => string.Equals(settings.CustomScheme, "Custom")
                ? ThemeManager.IsLightColor(ThemeManager.ParseColor(settings.CustomControlColor, Colors.White))
                : !string.Equals(settings.CustomScheme, "Dark", StringComparison.OrdinalIgnoreCase),
            _ => ThemeManager.IsSystemLight(),
        };
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        var maximized = WindowState == WindowState.Maximized;

        // WindowChrome 最大化时窗口超出屏幕各边，用内容边距补偿避免边缘被裁
        RootGrid.Margin = maximized
            ? new Thickness(
                SystemParameters.WindowResizeBorderThickness.Left,
                SystemParameters.WindowResizeBorderThickness.Top,
                SystemParameters.WindowResizeBorderThickness.Right,
                SystemParameters.WindowResizeBorderThickness.Bottom)
            : new Thickness(0);

        MaximizeGlyph.Text = maximized ? "\uE923" : "\uE922";
    }

    private void ShowPage(int index)
    {
        _currentPage = index == 0 ? "Home" : "Settings";
        if (index == 1)
        {
            _settingsTempVisible = true;
        }

        var isHome = index == 0;
        HomeView.Visibility = isHome ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = isHome ? Visibility.Collapsed : Visibility.Visible;

        // 切换页面时自动退出编辑集合/多选模式
        if (!isHome)
        {
            HomeView.ExitEditMode();
        }
        else
        {
            SettingsView.ExitMultiSelect();
        }

        RefreshTaskBar();

        foreach (var item in _navItems)
        {
            item.IsSelected = string.Equals(item.Page, _currentPage, StringComparison.OrdinalIgnoreCase);
        }

        // 页面切换动画：向上滑动 + 淡入
        Animations.SlideInUp(isHome ? (FrameworkElement)HomeView : SettingsView, 14, 280);
    }

    /// <summary>设置页关闭按钮（X）：未固定到任务栏时移除临时按钮，再回主页。</summary>
    private void OnSettingsGoHome()
    {
        var settings = SettingsManager.LoadSettings();
        var isFixed = settings.TaskBarItems.Any(i =>
            string.Equals(i.Page, "Settings", StringComparison.OrdinalIgnoreCase));
        if (!isFixed)
        {
            _settingsTempVisible = false;
        }

        ShowPage(0);
    }

    private void NavItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not NavItemViewModel item)
        {
            return;
        }

        if (string.Equals(item.Page, "Home", StringComparison.OrdinalIgnoreCase))
        {
            ShowPage(0);
        }
        else if (string.Equals(item.Page, "Settings", StringComparison.OrdinalIgnoreCase))
        {
            ShowPage(1);
        }
        else if (string.Equals(item.Page, "Cli", StringComparison.OrdinalIgnoreCase))
        {
            OpenCli();
        }
        else if (!string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            Launcher.Launch(item.ExecutablePath);
        }
    }

    /// <summary>打开 CLI 辅助悬浮层（任务栏生成临时对象）。</summary>
    private void OpenCli()
    {
        _cliTempVisible = true;
        CliOverlay.Visibility = Visibility.Visible;
        RefreshCliBlocks();
        RefreshTaskBar();
    }

    /// <summary>加载语句块并按分类分组构建卡片（记住各分类折叠状态）。</summary>
    private void RefreshCliBlocks()
    {
        var data = CliStore.Load();
        var groups = data.Blocks
            .GroupBy(b => string.IsNullOrWhiteSpace(b.Category) ? "默认" : b.Category.Trim())
            .OrderBy(g => g.Key, StringComparer.CurrentCulture)
            .ToList();

        CliBlocksPanel.Children.Clear();
        foreach (var group in groups)
        {
            var expanded = !_cliCategoryExpanded.TryGetValue(group.Key, out var value) || value;
            CliBlocksPanel.Children.Add(BuildCategoryCard(group.Key, group.ToList(), expanded));
        }

        UpdateCliToggleAllText();
    }

    private void UpdateCliToggleAllText()
    {
        var anyExpanded = _cliCategoryExpanded.Count == 0 || _cliCategoryExpanded.Values.Any(v => v);
        CliToggleAllText.Text = anyExpanded ? Loc("Cli_CollapseAll") : Loc("Cli_ExpandAll");
    }

    /// <summary>分类卡片（矩形）：标题行 + 可折叠内容；折叠/展开带向右拉伸 + 向下展开动画。</summary>
    private Border BuildCategoryCard(string category, List<CliBlock> blocks, bool expanded)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = Application.Current.TryFindResource("CardBg") as Brush ?? Brushes.White,
            BorderBrush = Application.Current.TryFindResource("CardBorder") as Brush ?? Brushes.Gray,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 6),
            Padding = new Thickness(10, 6, 10, 6),
        };

        var stack = new StackPanel();
        var header = new Grid { Cursor = Cursors.Hand };
        var title = new TextBlock
        {
            Text = category,
            FontWeight = FontWeights.SemiBold,
            FontSize = 12,
            Foreground = Application.Current.TryFindResource("TextSecondary") as Brush ?? Brushes.Gray,
        };
        var glyph = new TextBlock
        {
            Text = expanded ? "\uE70D" : "\uE76C",
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 10,
            Foreground = Application.Current.TryFindResource("TextSecondary") as Brush ?? Brushes.Gray,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        header.Children.Add(title);
        header.Children.Add(glyph);
        stack.Children.Add(header);

        var content = new StackPanel
        {
            Visibility = expanded ? Visibility.Visible : Visibility.Collapsed,
        };
        foreach (var block in blocks)
        {
            content.Children.Add(BuildBlockCard(block));
        }
        stack.Children.Add(content);
        card.Child = stack;

        var state = new CliCategoryState(category, glyph, content, expanded);
        header.MouseLeftButtonUp += (_, _) => ToggleCategoryCard(state);
        card.Tag = state;
        return card;
    }

    private sealed class CliCategoryState
    {
        public CliCategoryState(string category, TextBlock glyph, StackPanel content, bool expanded)
        {
            Category = category;
            Glyph = glyph;
            Content = content;
            Expanded = expanded;
        }

        public string Category { get; }
        public TextBlock Glyph { get; }
        public StackPanel Content { get; }
        public bool Expanded { get; set; }
    }

    private void ToggleCategoryCard(CliCategoryState state)
    {
        var expanded = !state.Expanded;
        state.Expanded = expanded;
        _cliCategoryExpanded[state.Category] = expanded;

        if (expanded)
        {
            state.Content.Visibility = Visibility.Visible;
            state.Content.MaxHeight = 0;
            state.Content.BeginAnimation(FrameworkElement.MaxHeightProperty,
                new DoubleAnimation(0, 2000, TimeSpan.FromMilliseconds(280))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                });
            state.Content.Opacity = 0;
            state.Content.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)));
            var translate = new TranslateTransform(-40, 0);
            state.Content.RenderTransform = translate;
            translate.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(-40, 0, TimeSpan.FromMilliseconds(280))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                });
        }
        else
        {
            var anim = new DoubleAnimation(state.Content.ActualHeight, 0, TimeSpan.FromMilliseconds(220));
            anim.Completed += (_, _) => state.Content.Visibility = Visibility.Collapsed;
            state.Content.BeginAnimation(FrameworkElement.MaxHeightProperty, anim);
            state.Content.BeginAnimation(OpacityProperty,
                new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220)));
        }

        state.Glyph.Text = expanded ? "\uE70D" : "\uE76C";
        UpdateCliToggleAllText();
    }

    private Border BuildBlockCard(CliBlock block)
    {
        var border = new Border
        {
            Background = Application.Current.TryFindResource("CardBg") as Brush ?? Brushes.White,
            BorderBrush = Application.Current.TryFindResource("CardBorder") as Brush ?? Brushes.Gray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 0, 6),
            Cursor = Cursors.Hand,
        };
        border.MouseLeftButtonUp += (_, _) => CliAppendBlock(block);

        var menu = new ContextMenu();
        var edit = new MenuItem { Header = Loc("Ctx_Edit") };
        edit.Click += (_, _) => CliEditBlock(block);
        var delete = new MenuItem { Header = Loc("Ctx_Delete") };
        delete.Click += (_, _) => CliDeleteBlock(block);
        menu.Items.Add(edit);
        menu.Items.Add(delete);
        border.ContextMenu = menu;

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = block.Name,
            FontWeight = FontWeights.SemiBold,
            FontSize = 13,
        });
        stack.Children.Add(new TextBlock
        {
            Text = block.Text,
            FontSize = 11,
            Foreground = Application.Current.TryFindResource("TextSecondary") as Brush ?? Brushes.Gray,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        border.Child = stack;
        return border;
    }

    private void CliAppendBlock(CliBlock block)
    {
        var current = CliInputBox.Text;
        var prefix = new string(' ', block.PrefixSpaces);
        var suffix = new string(' ', block.SuffixSpaces);

        if (current.Length == 0)
        {
            CliInputBox.Text = prefix + block.Text + suffix;
            return;
        }

        // 相邻块之间空格不叠加，只取最高数量
        var trailing = current.Length - current.TrimEnd().Length;
        CliInputBox.Text = current.TrimEnd() + new string(' ', Math.Max(trailing, block.PrefixSpaces)) + block.Text + suffix;
    }

    private void CliAddBlock_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new CliBlockEditDialog { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var data = CliStore.Load();
        data.Blocks.Add(new CliBlock
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = dialog.ResultName,
            Text = dialog.ResultText,
            PrefixSpaces = dialog.ResultPrefixSpaces,
            SuffixSpaces = dialog.ResultSuffixSpaces,
            Category = dialog.ResultCategory,
        });
        CliStore.Save(data);
        RefreshCliBlocks();
    }

    private void CliEditBlock(CliBlock block)
    {
        var dialog = new CliBlockEditDialog(block.Name, block.Text, block.PrefixSpaces,
            block.SuffixSpaces, block.Category) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var data = CliStore.Load();
        var target = data.Blocks.FirstOrDefault(b => b.Id == block.Id);
        if (target is null)
        {
            return;
        }

        target.Name = dialog.ResultName;
        target.Text = dialog.ResultText;
        target.PrefixSpaces = dialog.ResultPrefixSpaces;
        target.SuffixSpaces = dialog.ResultSuffixSpaces;
        target.Category = dialog.ResultCategory;
        CliStore.Save(data);
        RefreshCliBlocks();
    }

    private void CliDeleteBlock(CliBlock block)
    {
        var data = CliStore.Load();
        data.Blocks.RemoveAll(b => b.Id == block.Id);
        CliStore.Save(data);
        RefreshCliBlocks();
    }

    private void CliToggleAll_Click(object sender, MouseButtonEventArgs e)
    {
        var anyExpanded = _cliCategoryExpanded.Count == 0 || _cliCategoryExpanded.Values.Any(v => v);
        var target = !anyExpanded;

        var data = CliStore.Load();
        foreach (var key in data.Blocks
                     .Select(b => string.IsNullOrWhiteSpace(b.Category) ? "默认" : b.Category.Trim())
                     .Distinct())
        {
            _cliCategoryExpanded[key] = target;
        }

        RefreshCliBlocks();
    }

    /// <summary>关闭 CLI 悬浮层；reset=true 时点叉：剔除任务栏对象并重置页面。</summary>
    private void CloseCli(bool reset)
    {
        CliOverlay.Visibility = Visibility.Collapsed;
        if (reset)
        {
            _cliTempVisible = false;
            CliInputBox.Text = string.Empty;
        }

        // 无论点叉还是点空白，都刷新任务栏（选中状态/临时对象变化）
        RefreshTaskBar();
    }

    private void CliBackdrop_Click(object sender, MouseButtonEventArgs e) => CloseCli(reset: false);

    private void CliClose_Click(object sender, RoutedEventArgs e) => CloseCli(reset: true);

    private void CliExecute_Click(object sender, RoutedEventArgs e)
    {
        var command = CliInputBox.Text.Trim();
        if (string.IsNullOrEmpty(command))
        {
            return;
        }

        var shell = (CliShellBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "cmd";
        try
        {
            if (shell == "pwsh")
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "pwsh.exe", $"-NoExit -Command \"{command}\"") { UseShellExecute = true });
            }
            else
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "cmd.exe", $"/k {command}") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            AppDialog.Show(this, Loc("About_Name"), ex.Message);
        }
    }

    private void Home_Click(object sender, RoutedEventArgs e) => ShowPage(0);

    private void Settings_Click(object sender, RoutedEventArgs e) => ShowPage(1);

    /// <summary>Esc：编辑集合模式下退出编辑。</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && HomeView.IsEditing)
        {
            HomeView.ExitEditMode();
            e.Handled = true;
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
