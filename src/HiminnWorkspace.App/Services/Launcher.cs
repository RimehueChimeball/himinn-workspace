using System.Diagnostics;
using System.Windows;

namespace HiminnWorkspace.App.Services;

public static class Launcher
{
    public static void Launch(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"无法启动应用:\n{path}\n\n{ex.Message}",
                "希敏工作空间",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
