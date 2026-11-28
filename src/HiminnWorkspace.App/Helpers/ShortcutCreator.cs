using System.IO;
using System.Reflection;

namespace HiminnWorkspace.App.Helpers;

/// <summary>为启动器生成快捷方式（桌面 / 开始菜单）与「固定到系统任务栏」的尝试。</summary>
public static class ShortcutCreator
{
    private const string ShortcutName = "希敏工作空间";

    /// <summary>在指定目录创建指向本程序的快捷方式，返回快捷方式路径（失败返回 null）。</summary>
    public static string? CreateIn(string directory)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
            {
                return null;
            }

            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, ShortcutName + ".lnk");
            return CreateShortcut(path, exe) ? path : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>创建桌面快捷方式。</summary>
    public static string? CreateDesktop() =>
        CreateIn(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));

    /// <summary>创建开始菜单快捷方式。</summary>
    public static string? CreateStartMenu() =>
        CreateIn(Environment.GetFolderPath(Environment.SpecialFolder.Programs));

    /// <summary>
    /// 尝试固定到 Windows 任务栏：把快捷方式复制到「用户固定项目」目录。
    /// Windows 没有公开的固定 API，部分系统会忽略该目录，需用户手动拖拽；
    /// 返回 true 表示已写入固定目录。
    /// </summary>
    public static bool TryPinToTaskBar()
    {
        try
        {
            var pinnedDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar");
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
            {
                return false;
            }

            Directory.CreateDirectory(pinnedDir);
            return CreateShortcut(Path.Combine(pinnedDir, ShortcutName + ".lnk"), exe);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>通过 WScript.Shell COM 创建 .lnk（反射调用，避免 dynamic 编译依赖）。</summary>
    private static bool CreateShortcut(string shortcutPath, string targetPath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
            {
                return false;
            }

            var shell = Activator.CreateInstance(shellType);
            if (shell is null)
            {
                return false;
            }

            var shortcut = shellType.InvokeMember("CreateShortcut",
                BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
            if (shortcut is null)
            {
                return false;
            }

            var shortcutType = shortcut.GetType();
            shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
            shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut,
                new object[] { Path.GetDirectoryName(targetPath) ?? string.Empty });
            shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut,
                new object[] { targetPath + ",0" });
            shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut,
                new object[] { "希敏工作空间 - 桌面启动器" });
            shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
