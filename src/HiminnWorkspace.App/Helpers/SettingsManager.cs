using System.IO;
using System.Text.Json;

namespace HiminnWorkspace.App.Helpers;

/// <summary>默认设置值。</summary>
public static class AppDefaults
{
    public const string ThemeMode = "System";
    public const string ThemeColor = "#6DBBFF";
    public const string BackgroundMode = "Solid";
    public const string BackgroundColor = "#F3F3F3";
    public const string WallpaperPath = "";
    public const string CustomScheme = "Light";
    public const string CustomControlColor = "#FFFFFF";
    public const string FontColor = "#1B1B1B";
    public const string PageFontFamily = "";
    public const bool TitleBarOverlay = true;
    public const double TitleBarOverlayOpacity = 100;
    public const string TitleBarFontFamily = "";
}

public sealed class UserSettings
{
    public string ThemeMode { get; set; } = AppDefaults.ThemeMode;
    public string ThemeColor { get; set; } = AppDefaults.ThemeColor;
    public string BackgroundMode { get; set; } = AppDefaults.BackgroundMode;
    public string BackgroundColor { get; set; } = AppDefaults.BackgroundColor;
    public string WallpaperPath { get; set; } = AppDefaults.WallpaperPath;

    // 自定义背景模式
    public string CustomScheme { get; set; } = AppDefaults.CustomScheme;
    public string CustomControlColor { get; set; } = AppDefaults.CustomControlColor;
    public string FontColor { get; set; } = AppDefaults.FontColor;
    public string PageFontFamily { get; set; } = AppDefaults.PageFontFamily;
    public bool TitleBarOverlay { get; set; } = AppDefaults.TitleBarOverlay;
    public double TitleBarOverlayOpacity { get; set; } = AppDefaults.TitleBarOverlayOpacity;
    public string TitleBarFontFamily { get; set; } = AppDefaults.TitleBarFontFamily;
}

/// <summary>设置的本地持久化（JSON，存放于 %LOCALAPPDATA%\HiminnWorkspace）。</summary>
public static class SettingsManager
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HiminnWorkspace",
        "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>设置保存后触发，供界面刷新。</summary>
    public static event Action? Changed;

    public static UserSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return new UserSettings();
            }

            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<UserSettings>(json, JsonOptions) ?? new UserSettings();
        }
        catch
        {
            return new UserSettings();
        }
    }

    public static void SaveThemeMode(string mode) => Save(s => s.ThemeMode = mode);
    public static void SaveThemeColor(string color) => Save(s => s.ThemeColor = color);
    public static void SaveBackgroundMode(string mode) => Save(s => s.BackgroundMode = mode);
    public static void SaveBackgroundColor(string color) => Save(s => s.BackgroundColor = color);
    public static void SaveWallpaperPath(string path) => Save(s => s.WallpaperPath = path);
    public static void SaveCustomScheme(string scheme) => Save(s => s.CustomScheme = scheme);
    public static void SaveCustomControlColor(string color) => Save(s => s.CustomControlColor = color);
    public static void SaveFontColor(string color) => Save(s => s.FontColor = color);
    public static void SavePageFontFamily(string font) => Save(s => s.PageFontFamily = font);
    public static void SaveTitleBarOverlay(bool overlay) => Save(s => s.TitleBarOverlay = overlay);
    public static void SaveTitleBarOverlayOpacity(double opacity) => Save(s => s.TitleBarOverlayOpacity = opacity);
    public static void SaveTitleBarFontFamily(string font) => Save(s => s.TitleBarFontFamily = font);

    private static void Save(Action<UserSettings> mutate)
    {
        var settings = LoadSettings();
        mutate(settings);

        var directory = Path.GetDirectoryName(SettingsPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
        Changed?.Invoke();
    }
}
