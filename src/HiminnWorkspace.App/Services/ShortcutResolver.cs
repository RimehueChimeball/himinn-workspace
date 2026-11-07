using System.IO;

namespace HiminnWorkspace.App.Services;

/// <summary>
/// 快捷方式解析：.lnk 解析为实际目标文件（存实际路径与后缀更有意义），
/// .url 解析出 URL。返回目标与其后缀。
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
            else if (ext == ".url" && File.Exists(path))
            {
                foreach (var line in File.ReadAllLines(path))
                {
                    if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                    {
                        var url = line["URL=".Length..].Trim();
                        if (!string.IsNullOrWhiteSpace(url))
                        {
                            return (url, ".url");
                        }
                    }
                }
            }

            return (path, ext);
        }
        catch
        {
            return (path, Path.GetExtension(path).ToLowerInvariant());
        }
    }
}
