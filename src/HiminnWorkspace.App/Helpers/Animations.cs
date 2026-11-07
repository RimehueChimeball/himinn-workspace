using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace HiminnWorkspace.App.Helpers;

/// <summary>通用动画：进入时向上滑动 + 淡入；退出时原地淡出。</summary>
public static class Animations
{
    /// <summary>控件向上滑动 + 透明度渐显（通用进入动画，文本/卡片都适用）。</summary>
    public static void SlideInUp(UIElement element, double fromOffset = 20, int milliseconds = 240, int delayMilliseconds = 0)
    {
        var transform = element.RenderTransform as TranslateTransform;
        if (transform is null)
        {
            transform = new TranslateTransform();
            element.RenderTransform = transform;
        }

        // 清除旧动画并回到起始状态：保证延迟期间元素保持隐藏，避免开始播放时闪烁
        element.BeginAnimation(UIElement.OpacityProperty, null);
        transform.BeginAnimation(TranslateTransform.YProperty, null);
        element.Opacity = 0;
        transform.Y = fromOffset;

        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };

        var opacity = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(milliseconds))
        {
            BeginTime = TimeSpan.FromMilliseconds(delayMilliseconds),
            EasingFunction = ease,
        };
        var slide = new DoubleAnimation(fromOffset, 0, TimeSpan.FromMilliseconds(milliseconds))
        {
            BeginTime = TimeSpan.FromMilliseconds(delayMilliseconds),
            EasingFunction = ease,
        };

        element.BeginAnimation(UIElement.OpacityProperty, opacity);
        transform.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    /// <summary>原地透明度渐显。</summary>
    public static void FadeIn(UIElement element, int milliseconds = 200, int delayMilliseconds = 0)
    {
        var opacity = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(milliseconds))
        {
            BeginTime = TimeSpan.FromMilliseconds(delayMilliseconds),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        };
        element.BeginAnimation(UIElement.OpacityProperty, opacity);
    }

    /// <summary>原地透明度渐隐（可选完成回调）。</summary>
    public static void FadeOut(UIElement element, int milliseconds = 180, Action? onCompleted = null)
    {
        var opacity = new DoubleAnimation(0, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
        };

        if (onCompleted is not null)
        {
            opacity.Completed += (_, _) => onCompleted();
        }

        element.BeginAnimation(UIElement.OpacityProperty, opacity);
    }
}
