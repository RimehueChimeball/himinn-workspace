using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App.Views;

/// <summary>开始页：光遇风格（左侧 30% 告示板、右侧居中进入按钮、告示切换）。</summary>
public partial class StartPage : UserControl
{
    /// <summary>请求进入主页。</summary>
    public event Action? EnterRequested;

    public StartPage()
    {
        InitializeComponent();
        UpdateNoticeButtons(1);
    }

    /// <summary>设置开始页背景：有壁纸用图片，否则用主题窗口背景。</summary>
    public void ApplyBackground(string? wallpaperPath, Brush fallback)
    {
        if (!string.IsNullOrWhiteSpace(wallpaperPath) && File.Exists(wallpaperPath))
        {
            try
            {
                var bitmap = new BitmapImage(new Uri(wallpaperPath));
                bitmap.Freeze();
                BackgroundImage.Source = bitmap;
                BackgroundImage.Visibility = Visibility.Visible;
                RootGrid.Background = Brushes.Transparent;
                return;
            }
            catch
            {
                // 加载失败回退纯色
            }
        }

        BackgroundImage.Source = null;
        BackgroundImage.Visibility = Visibility.Collapsed;
        RootGrid.Background = fallback;
    }

    private void Enter_MouseUp(object sender, MouseButtonEventArgs e) => EnterRequested?.Invoke();

    private void Notice1_Click(object sender, RoutedEventArgs e) =>
        ShowNotice("Start_Notice1", "Start_Title1", 1);

    private void Notice2_Click(object sender, RoutedEventArgs e) =>
        ShowNotice("Start_Notice2", "Start_Title2", 2);

    /// <summary>切换告示文本（标题 + 正文，淡出 → 换字 → 淡入）。</summary>
    private void ShowNotice(string key, string titleKey, int index)
    {
        UpdateNoticeButtons(index);
        Animations.FadeOut(NoticeText, 120, () =>
        {
            NoticeTitle.Text = Loc(titleKey);
            NoticeText.Text = Loc(key);
            Animations.FadeIn(NoticeText, 180);
        });
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    private void UpdateNoticeButtons(int selected)
    {
        var highlight = Application.Current?.TryFindResource("ThemeColorSelected") as Brush;
        Notice1Button.Background = selected == 1 ? highlight : Brushes.Transparent;
        Notice2Button.Background = selected == 2 ? highlight : Brushes.Transparent;
    }
}
