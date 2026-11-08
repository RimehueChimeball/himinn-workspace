using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using HiminnWorkspace.App.Dialogs;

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
            AppDialog.Show(null, "希敏工作空间", $"无法启动应用:\n{path}\n\n{ex.Message}");
        }
    }

    /// <summary>以管理员身份运行（会触发 UAC 确认）。</summary>
    public static void RunAsAdmin(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Verb = "runas" });
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // 用户取消 UAC，静默忽略
        }
        catch (Exception ex)
        {
            AppDialog.Show(null, "希敏工作空间", $"无法以管理员身份启动应用:\n{path}\n\n{ex.Message}");
        }
    }
}
