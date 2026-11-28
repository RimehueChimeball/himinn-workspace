using Microsoft.Win32;

namespace HiminnWorkspace.App.Helpers;

/// <summary>开机自启动：写入当前用户注册表 Run 项（HKCU，无需管理员权限）。</summary>
public static class AutoStartHelper
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "HiminnWorkspace";

    /// <summary>当前是否已启用开机自启动。</summary>
    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(AppName) is string;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>启用/禁用开机自启动（写入或删除 Run 项）。</summary>
    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (key is null)
            {
                return;
            }

            if (enabled && !string.IsNullOrWhiteSpace(Environment.ProcessPath))
            {
                key.SetValue(AppName, $"\"{Environment.ProcessPath}\"");
            }
            else
            {
                key.DeleteValue(AppName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // 注册表写入失败忽略
        }
    }
}
