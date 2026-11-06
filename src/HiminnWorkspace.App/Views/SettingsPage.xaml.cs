using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HiminnWorkspace.App.Helpers;
using Microsoft.Win32;

namespace HiminnWorkspace.App.Views;

/// <summary>预设主题色。</summary>
public sealed record AccentOption(string Name, string Hex);

/// <summary>设置页：主题模式、主题色、自定义模式（控件配色/字体/标题栏/背景板）。</summary>
public partial class SettingsPage : UserControl
{
    private static readonly List<AccentOption> Accents = new()
    {
        new("浅蓝（默认）", "#6DBBFF"),
        new("Fluent 蓝", "#0078D4"),
        new("天蓝", "#4CC2FF"),
        new("青绿", "#00B7C3"),
        new("紫色", "#8E7CFF"),
        new("绿色", "#4CAF50"),
        new("橙色", "#FF9800"),
    };

    private bool _initializing = true;

    public SettingsPage()
    {
        InitializeComponent();
        PopulateFonts();
        AccentColorBox.ItemsSource = Accents;
        AccentColorBox.DisplayMemberPath = nameof(AccentOption.Name);
        LoadSettings();
        _initializing = false;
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

        var accent = Accents.FirstOrDefault(a =>
            string.Equals(a.Hex, NormalizeHex6(s.ThemeColor), StringComparison.OrdinalIgnoreCase)) ?? Accents[0];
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

        SolidRadio.IsChecked = s.BackgroundMode == "Solid";
        ImageRadio.IsChecked = s.BackgroundMode == "Image";
        WallpaperPathBox.Text = s.WallpaperPath ?? string.Empty;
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
