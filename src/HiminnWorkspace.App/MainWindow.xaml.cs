using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App;

public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();

        var chrome = new WindowChrome
        {
            CornerRadius = new CornerRadius(0),
            GlassFrameThickness = new Thickness(0),
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(8),
            UseAeroCaptionButtons = false,
        };
        WindowChrome.SetWindowChrome(this, chrome);
        WindowChrome.SetIsHitTestVisibleInChrome(SettingsButton, true);
        WindowChrome.SetIsHitTestVisibleInChrome(MinimizeButton, true);
        WindowChrome.SetIsHitTestVisibleInChrome(MaximizeButton, true);
        WindowChrome.SetIsHitTestVisibleInChrome(CloseButton, true);

        StateChanged += OnWindowStateChanged;
        SettingsManager.Changed += () => Dispatcher.BeginInvoke(ApplyAppearance);
        ThemeManager.ThemeChanged += () => Dispatcher.BeginInvoke(ApplyAppearance);

        Loaded += (_, _) =>
        {
            ApplyAppearance();
            ShowPage(0);
        };
    }

    /// <summary>应用背景层、内容区蒙层、标题栏配色与字体。</summary>
    private void ApplyAppearance()
    {
        var settings = SettingsManager.LoadSettings();
        var custom = string.Equals(settings.ThemeMode, "Custom", StringComparison.OrdinalIgnoreCase);

        var useImage = string.Equals(settings.BackgroundMode, "Image", StringComparison.OrdinalIgnoreCase) &&
                       !string.IsNullOrWhiteSpace(settings.WallpaperPath) &&
                       File.Exists(settings.WallpaperPath);

        // 背景层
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
                BackgroundColorLayer.Background = new SolidColorBrush(
                    ThemeManager.ParseColor(settings.BackgroundColor, Color.FromRgb(0xF3, 0xF3, 0xF3)));
            }
        }
        else
        {
            BackgroundImage.Source = null;
            BackgroundColorLayer.Background = new SolidColorBrush(
                ThemeManager.ParseColor(settings.BackgroundColor, Color.FromRgb(0xF3, 0xF3, 0xF3)));
        }

        // 内容区：纯色/常规模式透明（显露背景板颜色）；图片模式加半透明蒙层保证可读；自定义背景模式完全透明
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

        // 标题栏：浅色/深色方案使用方案标题栏色（DynamicResource）；自定义模式按“纯色覆盖 + 透明度”绘制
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
            // 恢复 XAML 中的 DynamicResource 绑定（方案标题栏色）
            TitleBarBorder.ClearValue(BackgroundProperty);
        }

        // 字体：页面字体全局；标题栏字体单独
        var pageFont = string.IsNullOrWhiteSpace(settings.PageFontFamily)
            ? new FontFamily("Segoe UI, Microsoft YaHei")
            : new FontFamily(settings.PageFontFamily);

        if (Application.Current is not null)
        {
            Application.Current.Resources["DefaultFontFamily"] = pageFont;
        }

        FontFamily = pageFont;
        TitleLabel.FontFamily = string.IsNullOrWhiteSpace(settings.TitleBarFontFamily)
            ? pageFont
            : new FontFamily(settings.TitleBarFontFamily);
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
        MaximizeGlyph.Text = maximized ? "\uE923" : "\uE922";
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // 点击按钮区域（含其内部图标）不触发窗口拖动
        var source = e.OriginalSource as DependencyObject;
        while (source is not null)
        {
            if (source is Button)
            {
                return;
            }

            if (source is Visual)
            {
                source = VisualTreeHelper.GetParent(source);
            }
            else
            {
                break;
            }
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        try
        {
            DragMove();
        }
        catch
        {
            // 拖动中断（如松开鼠标）时忽略
        }
    }

    private void ShowPage(int index)
    {
        var isHome = index == 0;
        HomeView.Visibility = isHome ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = isHome ? Visibility.Collapsed : Visibility.Visible;
        HomeNavButton.Style = (Style)FindResource(isHome ? "NavButtonSelected" : "NavButton");
        SettingsNavButton.Style = (Style)FindResource(isHome ? "NavButton" : "NavButtonSelected");
    }

    private void HomeNav_Click(object sender, RoutedEventArgs e) => ShowPage(0);

    private void SettingsNav_Click(object sender, RoutedEventArgs e) => ShowPage(1);

    private void Settings_Click(object sender, RoutedEventArgs e) => ShowPage(1);

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
