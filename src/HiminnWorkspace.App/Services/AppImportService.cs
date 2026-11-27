using System.IO;
using System.Security.Cryptography;
using System.Text;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App.Services;

/// <summary>单个文件的导入结果。</summary>
/// <param name="SourcePath">原始来源路径（用户拖入/选择的文件）。</param>
/// <param name="LaunchPath">实际启动路径（副本文件，或 exe 的原路径）。</param>
/// <param name="Extension">扩展名（小写）。</param>
/// <param name="Copied">是否复制到了数据目录副本目录。</param>
public sealed record ImportResult(string SourcePath, string LaunchPath, string Extension, bool Copied);

/// <summary>
/// 文件导入服务：快捷方式（.lnk/.url）与脚本（.bat/.cmd/.ps1）复制到数据目录 imports 目录，
/// 启动时优先使用副本（保留快捷方式的启动参数/工作目录等完整语义，脚本不依赖原位置）；
/// .exe 保持原路径不复制（大文件）。源文件更新后（哈希不同）在启动前自动同步副本。
/// </summary>
public static class AppImportService
{
    /// <summary>需要复制副本的扩展名（快捷方式 / 脚本等小文件）。</summary>
    private static readonly HashSet<string> CopyExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".lnk", ".url", ".bat", ".cmd", ".ps1",
    };

    /// <summary>导入副本目录。</summary>
    public static string ImportsDirectory => AppPaths.ImportsDirectory;

    /// <summary>该扩展名是否需要复制副本。</summary>
    public static bool NeedsCopy(string extension) =>
        CopyExtensions.Contains(extension.StartsWith('.') ? extension : "." + extension);

    /// <summary>
    /// 导入一个文件：快捷方式/脚本复制到 imports 目录并返回副本路径；exe 直接返回原路径。
    /// 源文件不存在时原样返回（由调用方决定处理）。
    /// </summary>
    public static ImportResult Import(string sourcePath)
    {
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (!File.Exists(sourcePath) || !NeedsCopy(ext))
        {
            return new ImportResult(sourcePath, sourcePath, ext, false);
        }

        try
        {
            Directory.CreateDirectory(ImportsDirectory);
            var copyPath = Path.Combine(ImportsDirectory, CopyFileNameFor(sourcePath));
            if (!File.Exists(copyPath) || !FilesEqual(sourcePath, copyPath))
            {
                File.Copy(sourcePath, copyPath, overwrite: true);
            }

            return new ImportResult(sourcePath, copyPath, ext, true);
        }
        catch
        {
            // 复制失败（权限等）：退回直接使用原路径
            return new ImportResult(sourcePath, sourcePath, ext, false);
        }
    }

    /// <summary>
    /// 启动前同步：源文件存在且与副本内容不同（哈希/大小比较）时刷新副本；
    /// 源文件不存在时保留副本不动。sourcePath 为空或与 launchPath 相同则不处理。
    /// </summary>
    public static void Sync(string? sourcePath, string launchPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(launchPath) ||
                string.Equals(sourcePath, launchPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!File.Exists(sourcePath) || !File.Exists(launchPath))
            {
                return;
            }

            if (!FilesEqual(sourcePath, launchPath))
            {
                File.Copy(sourcePath, launchPath, overwrite: true);
                // 副本内容更新：图标可能已变化，清除缓存让下次提取新图标
                IconExtractor.Invalidate(launchPath);
            }
        }
        catch
        {
            // 同步失败不打断启动
        }
    }

    /// <summary>根据源路径生成稳定的副本文件名：源路径 SHA256 前 12 位 + 原扩展名。</summary>
    public static string CopyFileNameFor(string sourcePath)
    {
        var normalized = sourcePath.Trim().ToLowerInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
        return hash[..12] + Path.GetExtension(sourcePath).ToLowerInvariant();
    }

    /// <summary>查找已有的导入副本（源文件已被删除时用于兜底）。</summary>
    public static string? TryGetCopy(string sourcePath)
    {
        try
        {
            var copyPath = Path.Combine(ImportsDirectory, CopyFileNameFor(sourcePath));
            return File.Exists(copyPath) ? copyPath : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 纠正显示名：历史数据中名称为副本哈希名（如 a1b2c3d4e5f6）时，替换为源文件名。
    /// 幂等，可安全用于每次加载。
    /// </summary>
    public static string NormalizeDisplayName(string name, string? sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return name;
        }

        var copyName = Path.GetFileNameWithoutExtension(CopyFileNameFor(sourcePath));
        if (string.Equals(name, copyName, StringComparison.OrdinalIgnoreCase))
        {
            return Path.GetFileNameWithoutExtension(sourcePath);
        }

        return name;
    }

    /// <summary>
    /// 启动前同步一个实例（根据 SourcePath / ExecutablePath 关系自动判断是否走副本同步）。
    /// </summary>
    public static void SyncItem(string? sourcePath, string launchPath) => Sync(sourcePath, launchPath);

    private static bool FilesEqual(string a, string b)
    {
        try
        {
            var fa = new FileInfo(a);
            var fb = new FileInfo(b);
            if (fa.Length != fb.Length)
            {
                return false;
            }

            using var sa = File.OpenRead(a);
            using var sb = File.OpenRead(b);
            return SHA256.HashData(sa).SequenceEqual(SHA256.HashData(sb));
        }
        catch
        {
            return true; // 无法比较时视为相同，避免无谓覆盖
        }
    }
}
