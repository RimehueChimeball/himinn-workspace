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
    public const string CustomScheme = "Dark";
    public const string CustomControlColor = "#FFFFFF";
    public const string FontColor = "#1B1B1B";
    public const string PageFontFamily = "";
    public const bool TitleBarOverlay = true;
    public const double TitleBarOverlayOpacity = 100;
    public const string TitleBarFontFamily = "";
    public const double PanelOpacity = 50;
    public const string HomeLabelStyle = "System";
    public const string Language = "";
    public const bool CloseToTray = true;
    public const bool AskOnClose = true;
    public const bool SkipStartPage = false;

    /// <summary>全局热键（如 Ctrl+Alt+H；空表示不启用）。</summary>
    public const string Hotkey = "";

    /// <summary>默认任务栏按钮：主页、设置。</summary>
    public static List<TaskBarItem> CreateDefaultTaskBarItems() => new()
    {
        new TaskBarItem { Id = "home", Title = "主页", Icon = "\uE80F", Page = "Home" },
        new TaskBarItem { Id = "settings", Title = "设置", Icon = "\uE713", Page = "Settings" },
    };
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

    // 任务栏
    public bool TaskBarVisible { get; set; } = true;
    public List<TaskBarItem> TaskBarItems { get; set; } = new();

    /// <summary>卡片/任务栏统一半透明模板的透明度（0-100）。</summary>
    public double PanelOpacity { get; set; } = AppDefaults.PanelOpacity;

    /// <summary>主页实例显示名称样式：System（白色字体+黑色描边）/ Personalized（跟随个性化）。</summary>
    public string HomeLabelStyle { get; set; } = AppDefaults.HomeLabelStyle;

    /// <summary>界面语言（zh-CN / en-US / 其他来自 Lang/*.json）。</summary>
    public string Language { get; set; } = AppDefaults.Language;

    /// <summary>关闭窗口时隐藏到托盘（true）或直接退出（false）。</summary>
    public bool CloseToTray { get; set; } = AppDefaults.CloseToTray;

    /// <summary>关闭窗口时弹窗询问。</summary>
    public bool AskOnClose { get; set; } = AppDefaults.AskOnClose;

    /// <summary>跳过开始页直接进主页。</summary>
    public bool SkipStartPage { get; set; } = AppDefaults.SkipStartPage;

    /// <summary>全局热键（如 Ctrl+Alt+H；空表示不启用）。</summary>
    public string Hotkey { get; set; } = AppDefaults.Hotkey;
}

/// <summary>任务栏按钮条目。</summary>
public sealed class TaskBarItem
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;

    /// <summary>内置页面：Home / Settings；空字符串表示运行程序。</summary>
    public string Page { get; set; } = string.Empty;

    /// <summary>运行程序的路径（Page 为空时使用）。</summary>
    public string ExecutablePath { get; set; } = string.Empty;
}

/// <summary>设置的本地持久化（JSON，存放于 %LOCALAPPDATA%\HiminnWorkspace）。</summary>
public static class SettingsManager
{
    private static readonly string SettingsPath = Path.Combine(
        AppPaths.DataDirectory,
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
                var fresh = new UserSettings();
                fresh.TaskBarItems = AppDefaults.CreateDefaultTaskBarItems();
                return fresh;
            }

            var json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<UserSettings>(json, JsonOptions) ?? new UserSettings();
            if (settings.TaskBarItems is null || settings.TaskBarItems.Count == 0)
            {
                settings.TaskBarItems = AppDefaults.CreateDefaultTaskBarItems();
            }

            return settings;
        }
        catch
        {
            var fallback = new UserSettings();
            fallback.TaskBarItems = AppDefaults.CreateDefaultTaskBarItems();
            return fallback;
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
    public static void SaveTaskBarVisible(bool visible) => Save(s => s.TaskBarVisible = visible);
    public static void SaveTaskBarItems(List<TaskBarItem> items) => Save(s => s.TaskBarItems = items);
    public static void SavePanelOpacity(double opacity) => Save(s => s.PanelOpacity = opacity);
    public static void SaveHomeLabelStyle(string style) => Save(s => s.HomeLabelStyle = style);
    public static void SaveLanguage(string language) => Save(s => s.Language = language);
    public static void SaveCloseToTray(bool closeToTray) => Save(s => s.CloseToTray = closeToTray);
    public static void SaveAskOnClose(bool ask) => Save(s => s.AskOnClose = ask);
    public static void SaveSkipStartPage(bool skip) => Save(s => s.SkipStartPage = skip);
    public static void SaveHotkey(string hotkey) => Save(s => s.Hotkey = hotkey);

    /// <summary>自定义模式方案目录（%LOCALAPPDATA%\HiminnWorkspace\schemes）。</summary>
    public static string GetSchemesDirectory()
    {
        var dir = Path.Combine(AppPaths.DataDirectory, "schemes");
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>把当前设置保存为方案文件。</summary>
    public static void SaveSchemeFile(string path, UserSettings settings)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(settings, JsonOptions));
    }

    /// <summary>读取方案文件（无效时返回 null）。</summary>
    public static UserSettings? LoadSchemeFile(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            return JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(path), JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>应用整套设置（导入方案）。</summary>
    public static void ApplySettings(UserSettings settings)
    {
        var directory = Path.GetDirectoryName(SettingsPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
        Changed?.Invoke();
    }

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
