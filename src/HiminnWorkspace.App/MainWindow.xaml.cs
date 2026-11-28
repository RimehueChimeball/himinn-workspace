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

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly ObservableCollection<NavItemViewModel> _navItems = new();
    private string _currentPage = "Home";
    private bool _settingsTempVisible;
    private bool _cliTempVisible;
    private readonly System.Collections.Generic.List<string> _cliExpandedPaths = new();
    private Point? _cliBlockDragStart;
    private Point? _cliCategoryDragStart;
    private WinForms.NotifyIcon? _trayIcon;
    private HwndSource? _hwndSource;
    private int _hotkeyId;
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

            // 启动时窗口居中（按主屏幕工作区）
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Left + Math.Max(0, (workArea.Width - Width) / 2);
            Top = workArea.Top + Math.Max(0, (workArea.Height - Height) / 2);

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
            var dialog = new CloseConfirmDialog(settings.AskOnClose, settings.CloseToTray) { Owner = this };
            if (dialog.ShowDialog() != true)
            {
                // 取消：不关闭
                e.Cancel = true;
                base.OnClosing(e);
                return;
            }

            // 确认时把弹窗里的选择写回设置：关闭行为 + 关闭时询问
            SettingsManager.SaveCloseToTray(dialog.ResultAction == CloseAction.HideToTray);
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

        // 全局热键：注册消息钩子并按设置注册/更新
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);
        ApplyHotkey();
        SettingsManager.Changed += () => Dispatcher.BeginInvoke(ApplyHotkey);
    }

    /// <summary>按设置注册全局热键（热键字符串无效/为空时注销）。</summary>
    private void ApplyHotkey()
    {
        if (_hotkeyId != 0 && _hwndSource is not null)
        {
            UnregisterHotKey(_hwndSource.Handle, _hotkeyId);
            _hotkeyId = 0;
        }

        if (_hwndSource is null)
        {
            return;
        }

        var settings = SettingsManager.LoadSettings();
        if (HotkeyHelper.TryParse(settings.Hotkey, out var modifiers, out var virtualKey))
        {
            _hotkeyId = 0x7A11;
            RegisterHotKey(_hwndSource.Handle, _hotkeyId, modifiers, virtualKey);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WmHotkey = 0x0312;
        if (msg == WmHotkey && wParam.ToInt32() == _hotkeyId && _hotkeyId != 0)
        {
            ShowFromTray();
            handled = true;
        }

        return IntPtr.Zero;
    }

    /// <summary>应用背景层、内容区蒙层、标题栏配色与字体，并刷新任务栏。</summary>
    private void ApplyAppearance()
    {
        var settings = SettingsManager.LoadSettings();
        var custom = string.Equals(settings.ThemeMode, "Custom", StringComparison.OrdinalIgnoreCase);

        // 壁纸缺失时用数据目录副本兜底
        var wallpaper = WallpaperHelper.Resolve(settings.WallpaperPath);
        var useImage = custom &&
                       string.Equals(settings.BackgroundMode, "Image", StringComparison.OrdinalIgnoreCase) &&
                       wallpaper is not null;

        if (useImage)
        {
            try
            {
                BackgroundImage.Source = new BitmapImage(new Uri(wallpaper!));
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

        StartView.ApplyBackground(useImage ? wallpaper : null, GetWindowBg());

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

        // 注：任务栏按钮动画只在悬停切换等场景由调用方控制，避免频繁刷新时反复播放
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
            var outcome = Launcher.Execute(item.ExecutablePath);
            if (outcome.Missing)
            {
                AppDialog.Show(this, Loc("About_Name"),
                    string.Format(Loc("Instance_MissingHint"), item.ExecutablePath));
            }
        }
    }

    /// <summary>任务栏程序按钮右键：运行。</summary>
    private void NavMenuRun_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is NavItemViewModel item &&
            !string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            var outcome = Launcher.Execute(item.ExecutablePath);
            if (outcome.Missing)
            {
                AppDialog.Show(this, Loc("About_Name"),
                    string.Format(Loc("Instance_MissingHint"), item.ExecutablePath));
            }
        }
    }

    /// <summary>任务栏程序按钮右键：以管理员身份运行。</summary>
    private void NavMenuRunAsAdmin_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is NavItemViewModel item &&
            !string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            Launcher.RunAsAdmin(item.ExecutablePath);
        }
    }

    /// <summary>任务栏程序按钮右键：打开文件所在位置。</summary>
    private void NavMenuOpenLocation_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not NavItemViewModel item ||
            string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            return;
        }

        var path = item.ExecutablePath;
        if (!System.IO.File.Exists(path) && !System.IO.Directory.Exists(path))
        {
            AppDialog.Show(this, Loc("About_Name"), string.Format(Loc("Ctx_OpenLocationFailed"), path));
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "explorer.exe",
                System.IO.Directory.Exists(path) ? $"\"{path}\"" : $"/select,\"{path}\"") { UseShellExecute = true });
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
