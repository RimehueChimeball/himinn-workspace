using System.IO;

namespace HiminnWorkspace.App.Helpers;

/// <summary>
/// 壁纸管理：选择时复制到数据目录 wallpaper 目录（副本为权威文件），
/// 原图丢失时用副本兜底；副本也丢失时回退纯色背景。
/// </summary>
public static class WallpaperHelper
{
    private static string WallpaperDirectory => Path.Combine(AppPaths.DataDirectory, "wallpaper");

    /// <summary>把壁纸复制到数据目录，返回副本路径（复制失败返回原路径）。</summary>
    public static string Import(string sourcePath)
    {
        try
        {
            if (!File.Exists(sourcePath))
            {
                return sourcePath;
            }

            Directory.CreateDirectory(WallpaperDirectory);
            var copyPath = Path.Combine(WallpaperDirectory, "wallpaper" + Path.GetExtension(sourcePath).ToLowerInvariant());
            if (!string.Equals(sourcePath, copyPath, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(sourcePath, copyPath, overwrite: true);
            }

            return copyPath;
        }
        catch
        {
            return sourcePath;
        }
    }

    /// <summary>
    /// 解析要使用的壁纸路径：配置路径存在则用配置；否则回退数据目录副本（任意图片）；
    /// 都没有返回 null（由调用方使用纯色背景）。
    /// </summary>
    public static string? Resolve(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath) && File.Exists(configuredPath))
        {
            return configuredPath;
        }

        try
        {
            if (Directory.Exists(WallpaperDirectory))
            {
                var copy = Directory
                    .GetFiles(WallpaperDirectory)
                    .FirstOrDefault(f => Path.GetExtension(f) is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp");
                if (copy is not null)
                {
                    return copy;
                }
            }
        }
        catch
        {
            // 忽略
        }

        return null;
    }
}
