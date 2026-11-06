using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Wpf.Ui.Appearance;

namespace HiminnWorkspace.App.Helpers;

/// <summary>主题与配色管理：WPF-UI 控件主题 + 自定义调色板。</summary>
public sealed class ThemeManager
{
    /// <summary>主题应用后触发。</summary>
    public static event Action? ThemeChanged;

    private static System.Windows.Threading.DispatcherTimer? _pollTimer;

    public static void Initialize() => Refresh();

    public static void Refresh()
    {
        var settings = SettingsManager.LoadSettings();
        ApplyThemeColor(ParseColor(settings.ThemeColor, Color.FromRgb(0x6D, 0xBB, 0xFF)));
        ApplyThemeMode(settings.ThemeMode);
    }

    /// <summary>应用主题模式：Light / Dark / System / Custom。</summary>
    public static void ApplyThemeMode(string? mode)
    {
        EnsurePollTimer();

        var settings = SettingsManager.LoadSettings();
        switch (mode)
        {
            case "Light":
                ApplyThemeColor(ParseColor(settings.ThemeColor, Color.FromRgb(0x6D, 0xBB, 0xFF)));
                ApplyPalette(true);
                ApplyUiTheme(true);
                break;
            case "Dark":
                ApplyThemeColor(ParseColor(settings.ThemeColor, Color.FromRgb(0x6D, 0xBB, 0xFF)));
                ApplyPalette(false);
                ApplyUiTheme(false);
                break;
            case "Custom":
                ApplyThemeColor(ParseColor(settings.ThemeColor, Color.FromRgb(0x6D, 0xBB, 0xFF)));
                ApplyCustomScheme(settings);
                break;
            default:
                var light = IsSystemLight();
                ApplyThemeColor(ParseColor(settings.ThemeColor, Color.FromRgb(0x6D, 0xBB, 0xFF)));
                ApplyPalette(light);
                ApplyUiTheme(light);
                break;
        }

        ThemeChanged?.Invoke();
    }

    /// <summary>应用主题色。</summary>
    public static void ApplyThemeColor(Color color)
    {
        SetBrush("ColorForTheme", color);
        SetBrush("ThemeColor", color);
        SetBrush("ThemeColorSelected", Color.FromArgb(0xD9, color.R, color.G, color.B));
        SetBrush("ThemeColorPressed", Color.FromArgb(0xB3, color.R, color.G, color.B));
        ThemeChanged?.Invoke();
    }

    /// <summary>系统是否浅色主题。</summary>
    public static bool IsSystemLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            return value is int v && v == 1;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>颜色解析（失败返回 fallback）。</summary>
    public static Color ParseColor(string? text, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        try
        {
            return (Color)ColorConverter.ConvertFromString(text);
        }
        catch
        {
            return fallback;
        }
    }

    /// <summary>颜色是否偏亮。</summary>
    public static bool IsLightColor(Color color)
    {
        return 0.299 * color.R + 0.587 * color.G + 0.114 * color.B > 128;
    }

    private static void ApplyCustomScheme(UserSettings settings)
    {
        var scheme = settings.CustomScheme;
        if (string.Equals(scheme, "Dark", StringComparison.OrdinalIgnoreCase))
        {
            ApplyPalette(false);
            ApplyUiTheme(false);
        }
        else if (string.Equals(scheme, "Custom", StringComparison.OrdinalIgnoreCase))
        {
            var color = ParseColor(settings.CustomControlColor, Colors.White);
            var light = IsLightColor(color);
            ApplyPalette(light, color);
            ApplyUiTheme(light);
        }
        else
        {
            ApplyPalette(true);
            ApplyUiTheme(true);
        }

        // 自定义背景模式：标题栏为半透明主题色覆盖，文字与按钮统一为白色风格
        SetBrush("TitleBarForeground", Colors.White);
        SetBrush("TitleBarButtonHover", Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF));
        SetBrush("TitleBarButtonPressed", Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));

        // 自定义颜色方案：文字颜色由用户指定（自定义控件背景与字体颜色）
        if (string.Equals(scheme, "Custom", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(settings.FontColor))
        {
            SetBrush("TextPrimary", ParseColor(settings.FontColor, Colors.White));
        }
    }

    /// <summary>
    /// 应用调色板：窗口背景与卡片/容器背景使用明显不同的明度，保证层次可分辨。
    /// </summary>
    public static void ApplyPalette(bool light, Color? cardOverride = null)
    {
        // 卡片/任务栏/设置卡片统一半透明模板：同一表面色 + 可调透明度
        var opacity = Math.Clamp(SettingsManager.LoadSettings().PanelOpacity, 0, 100);
        var alpha = (byte)Math.Round(opacity / 100.0 * 255);
        var surface = cardOverride ?? (light ? Colors.White : Color.FromRgb(0x2D, 0x2D, 0x2D));
        var surfaceBrush = Color.FromArgb(alpha, surface.R, surface.G, surface.B);

        if (light)
        {
            SetBrush("WindowBg", Color.FromRgb(0xF3, 0xF3, 0xF3));
            SetBrush("CardBg", surfaceBrush);
            SetBrush("SettingsCardBg", surfaceBrush);
            SetBrush("SideBarBg", surfaceBrush);
            SetBrush("CardBorder", Color.FromRgb(0xE2, 0xE2, 0xE2));
            SetBrush("TextPrimary", Color.FromRgb(0x1B, 0x1B, 0x1B));
            SetBrush("TextSecondary", Color.FromRgb(0x6B, 0x6B, 0x6B));
            SetBrush("HoverBg", Color.FromRgb(0xE8, 0xE8, 0xE8));
            SetBrush("ChipBg", Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF));
            SetBrush("TitleBarBg", Color.FromRgb(0xED, 0xED, 0xED));
            SetBrush("TitleBarForeground", Color.FromRgb(0x1B, 0x1B, 0x1B));
            SetBrush("TitleBarButtonHover", Color.FromRgb(0xDC, 0xDC, 0xDC));
            SetBrush("TitleBarButtonPressed", Color.FromRgb(0xCF, 0xCF, 0xCF));

            ApplyHomeLabelStyle();
        }
        else
        {
            SetBrush("WindowBg", Color.FromRgb(0x1E, 0x1E, 0x1E));
            SetBrush("CardBg", surfaceBrush);
            SetBrush("SettingsCardBg", surfaceBrush);
            SetBrush("SideBarBg", surfaceBrush);
            SetBrush("CardBorder", Color.FromRgb(0x3C, 0x3C, 0x3C));
            SetBrush("TextPrimary", Color.FromRgb(0xFF, 0xFF, 0xFF));
            SetBrush("TextSecondary", Color.FromRgb(0xA3, 0xA3, 0xA3));
            SetBrush("HoverBg", Color.FromRgb(0x38, 0x38, 0x38));
            SetBrush("ChipBg", Color.FromArgb(0xB3, 0x00, 0x00, 0x00));
            SetBrush("TitleBarBg", Color.FromRgb(0x2A, 0x2A, 0x2A));
            SetBrush("TitleBarForeground", Color.FromRgb(0xFF, 0xFF, 0xFF));
            SetBrush("TitleBarButtonHover", Color.FromRgb(0x38, 0x38, 0x38));
            SetBrush("TitleBarButtonPressed", Color.FromRgb(0x44, 0x44, 0x44));

            ApplyHomeLabelStyle();
        }
    }

    /// <summary>主页卡片文字样式：系统样式（白字+黑描边）或跟随个性化。</summary>
    private static void ApplyHomeLabelStyle()
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        var style = SettingsManager.LoadSettings().HomeLabelStyle;
        if (string.Equals(style, "System", StringComparison.OrdinalIgnoreCase))
        {
            SetBrush("HomeLabelForeground", Colors.White);
            var effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 2.5,
                ShadowDepth = 0,
                Opacity = 0.9,
            };
            effect.Freeze();
            app.Resources["HomeLabelEffect"] = effect;
        }
        else
        {
            app.Resources["HomeLabelForeground"] = app.Resources["TextPrimary"];
            app.Resources["HomeLabelEffect"] = null;
        }
    }

    private static void ApplyUiTheme(bool light)
    {
        ApplicationThemeManager.Apply(light ? ApplicationTheme.Light : ApplicationTheme.Dark);
    }

    private static void SetBrush(string key, Color color)
    {
        if (Application.Current is null)
        {
            return;
        }

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Application.Current.Resources[key] = brush;
    }

    private static SolidColorBrush CreateBrush(Color color, double opacity)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    private static void EnsurePollTimer()
    {
        if (_pollTimer is not null)
        {
            return;
        }

        _pollTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1),
        };
        _pollTimer.Tick += (_, _) =>
        {
            var currentMode = SettingsManager.LoadSettings().ThemeMode;
            if (currentMode == "System")
            {
                var light = IsSystemLight();
                ApplyPalette(light);
                ApplyUiTheme(light);
                ThemeChanged?.Invoke();
            }
        };
        _pollTimer.Start();
    }
}
