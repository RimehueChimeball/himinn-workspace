using System.IO;
using System.IO.Compression;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App.Services;

/// <summary>
/// 数据备份：把数据目录中的核心文件（实例列表 / 设置 / CLI 语句块 / 历史清单）打包为 zip，
/// 或从 zip 恢复（覆盖现有同名文件）。图标缓存与导入副本目录不打包（可由原件重建）。
/// </summary>
public static class BackupService
{
    private static readonly string[] Files =
    {
        "apps.json", "settings.json", "cli.json", "instance-history.txt",
    };

    /// <summary>导出核心数据到指定 zip 文件。</summary>
    public static void Export(string zipPath)
    {
        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var name in Files)
        {
            var full = Path.Combine(AppPaths.DataDirectory, name);
            if (File.Exists(full))
            {
                zip.CreateEntryFromFile(full, name);
            }
        }
    }

    /// <summary>从 zip 导入核心数据（覆盖现有文件）。</summary>
    public static void Import(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var entry in zip.Entries)
        {
            // 只取文件名，防止路径穿越；只恢复白名单文件
            var name = Path.GetFileName(entry.FullName);
            if (!Files.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            entry.ExtractToFile(Path.Combine(AppPaths.DataDirectory, name), overwrite: true);
        }
    }
}
