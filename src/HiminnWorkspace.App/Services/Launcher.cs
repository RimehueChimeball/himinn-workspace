using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using HiminnWorkspace.App.Dialogs;
using HiminnWorkspace.App.Models;

namespace HiminnWorkspace.App.Services;

/// <summary>实例启动结果（供调用方持久化固化字符串/缺失标记）。</summary>
public sealed record LaunchOutcome(bool Missing, bool Launched, string? FrozenString);

public static class Launcher
{
    /// <summary>可直接执行的文件后缀（直接 Process.Start，无需固化字符串）。</summary>
    private static readonly HashSet<string> ExecutableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".ps1", ".com",
    };

    /// <summary>目标是否为可直接执行的文件类型。</summary>
    public static bool IsExecutableType(string? extension)
    {
        var ext = (extension ?? string.Empty).Trim();
        if (ext.Length == 0)
        {
            return false;
        }

        if (!ext.StartsWith('.'))
        {
            ext = "." + ext;
        }

        return ExecutableExtensions.Contains(ext.ToLowerInvariant());
    }

    /// <summary>
    /// 启动实例：每次启动都检查目标是否存在；不存在时返回 Missing（不执行）。
    /// 非可执行目标（.url / 文件夹等）成功启动后会重新读取并返回最新的固化字符串。
    /// </summary>
    public static LaunchOutcome Execute(AppItem item) =>
        Execute(item.ExecutablePath, item.CustomRunner, item.Extension);

    public static LaunchOutcome Execute(string path, string? customRunner = null, string? extension = null)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return new LaunchOutcome(true, false, null);
        }

        // 每次启动都检查目标是否存在（文件夹实例用 Directory 判断）
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return new LaunchOutcome(true, false, null);
        }

        var ext = string.IsNullOrWhiteSpace(extension) ? Path.GetExtension(path) : extension;
        var isExecutable = IsExecutableType(ext);
        var frozen = isExecutable ? null : ReadFrozenString(path);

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

            return new LaunchOutcome(false, true, frozen);
        }
        catch (Exception ex)
        {
            AppDialog.Show(null, Loc("About_Name"), string.Format(Loc("Launch_Failed"), path, ex.Message));
            return new LaunchOutcome(false, false, frozen);
        }
    }

    /// <summary>兼容旧调用：忽略启动结果。</summary>
    public static void Launch(string path, string? customRunner = null) => Execute(path, customRunner);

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

    /// <summary>
    /// 把非可执行目标固化为字符串：.url 读取文件内的 URL= 内容（文件更新后即时生效），
    /// 其余（文件夹、普通文件等）使用路径本身。
    /// </summary>
    public static string ReadFrozenString(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".url")
        {
            try
            {
                foreach (var line in File.ReadAllLines(path))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                    {
                        var url = trimmed[4..].Trim();
                        if (url.Length > 0)
                        {
                            return url;
                        }
                    }
                }
            }
            catch
            {
                // 读取失败时回退为路径
            }
        }

        return path;
    }

    private static string Loc(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;
}
