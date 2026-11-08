using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace HiminnWorkspace.App.Helpers;

/// <summary>根据扩展名决定是否显示“以管理员身份运行”（exe/lnk/bat/cmd 显示，url 等隐藏）。</summary>
public sealed class ExecutableVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var ext = (value as string)?.ToLowerInvariant();
        return ext is ".exe" or ".lnk" or ".bat" or ".cmd"
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
