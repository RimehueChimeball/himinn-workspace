using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using HiminnWorkspace.App.Dialogs;

namespace HiminnWorkspace.App.Services;

public static class Launcher
{
    public static void Launch(string path, string? customRunner = null)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(customRunner) && File.Exists(customRunner))
            {
                Process.Start(new ProcessStartInfo(customRunner, $"\"{path}\"") { UseShellExecute = true });
            }
            else
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            AppDialog.Show(null, Loc("About_Name"), string.Format(Loc("Launch_Failed"), path, ex.Message));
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
            AppDialog.Show(null, Loc("About_Name"), string.Format(Loc("Launch_RunAsAdminFailed"), path, ex.Message));
        }
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;
}
