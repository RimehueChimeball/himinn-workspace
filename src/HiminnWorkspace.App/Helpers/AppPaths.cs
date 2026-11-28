using System.IO;

namespace HiminnWorkspace.App.Helpers;

/// <summary>
/// 应用数据路径：
/// - 开发运行（exe 在 bin 目录下）→ %LOCALAPPDATA%\HiminnWorkspace-Dev；
/// - 便携版（exe 同级可写且无安装标记）→ exe 同级 data 目录；
/// - 安装版（存在 installed.txt 标记或 exe 目录不可写）→ %LOCALAPPDATA%\HiminnWorkspace。
/// </summary>
public static class AppPaths
{
    private const string InstallMarker = "installed.txt";

    private static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HiminnWorkspace");

    /// <summary>是否在开发目录（bin）运行；打包发布的 exe 不在 bin 下。</summary>
    public static bool IsDevelopment =>
        Environment.ProcessPath?.Contains(@"\bin\", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>exe 所在目录（未知时为 null）。</summary>
    private static string? ExeDirectory =>
        string.IsNullOrWhiteSpace(Environment.ProcessPath) ? null : Path.GetDirectoryName(Environment.ProcessPath);

    /// <summary>是否便携模式（exe 同级可写且存在安装标记则不是）。</summary>
    public static bool IsPortable
    {
        get
        {
            var exeDir = ExeDirectory;
            if (string.IsNullOrWhiteSpace(exeDir) || IsDevelopment)
            {
                return false;
            }

            if (File.Exists(Path.Combine(exeDir, InstallMarker)))
            {
                return false;
            }

            try
            {
                var probe = Path.Combine(exeDir, ".write-probe");
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>当前数据目录（开发：-Dev；便携：exe\data；安装：LOCALAPPDATA\HiminnWorkspace）。</summary>
    public static string DataDirectory =>
        IsDevelopment ? Root + "-Dev"
            : IsPortable ? Path.Combine(ExeDirectory!, "data")
            : Root;

    /// <summary>导入对象副本目录（快捷方式 / 脚本等小文件复制到此处，exe 不复制）。</summary>
    public static string ImportsDirectory => Path.Combine(DataDirectory, "imports");
}
