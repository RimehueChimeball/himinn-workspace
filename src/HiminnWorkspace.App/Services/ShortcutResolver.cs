using System.IO;

namespace HiminnWorkspace.App.Services;

/// <summary>
/// 快捷方式解析：.lnk 解析为实际目标文件（存实际路径与后缀更有意义）；
/// .url 保留文件路径（每次启动由 Shell 读取文件，用户更新内容即时生效）。
/// </summary>
public static class ShortcutResolver
{
    public static (string Target, string Extension) Resolve(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return (path, string.Empty);
            }

            var ext = Path.GetExtension(path).ToLowerInvariant();

            if (ext == ".lnk")
            {
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType is not null)
                {
                    dynamic shell = Activator.CreateInstance(shellType)!;
                    dynamic shortcut = shell.CreateShortcut(path);
                    string target = shortcut.TargetPath;
                    if (!string.IsNullOrWhiteSpace(target) && File.Exists(target))
                    {
                        return (target, Path.GetExtension(target).ToLowerInvariant());
                    }
                }
            }

            // .url 等：保留文件路径本身（不在导入时固化内容）
            return (path, ext);
        }
        catch
        {
            return (path, Path.GetExtension(path).ToLowerInvariant());
        }
    }
}
