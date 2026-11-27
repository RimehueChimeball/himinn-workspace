using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HiminnWorkspace.App.Services;

/// <summary>
/// 通过 Windows Shell 接口提取文件图标：优先 256px 大图标，快捷方式解析原始目标（无角标）。
/// 缓存：内存 + 磁盘（%LOCALAPPDATA%\HiminnWorkspace\icons，按路径哈希存 PNG，只提取一次）。
/// </summary>
public static class IconExtractor
{
    private const uint SHGFI_ICON = 0x100;
    private const uint SHGFI_LARGEICON = 0x0;
    private const uint SHGFI_SYSICONINDEX = 0x4000;
    private const int SHIL_JUMBO = 0x4;
    private const uint ILD_TRANSPARENT = 0x1;

    private static readonly Dictionary<string, BitmapSource?> MemoryCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();

    private static string IconDirectory => Path.Combine(
        HiminnWorkspace.App.Helpers.AppPaths.DataDirectory,
        "icons");

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [ComImport]
    [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageList
    {
        [PreserveSig] int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);
        [PreserveSig] int ReplaceIcon(int i, IntPtr hicon, ref int pi);
        [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
        [PreserveSig] int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
        [PreserveSig] int AddMasked(IntPtr hbmImage, int crMask, ref int pi);
        [PreserveSig] int Draw(IntPtr pimldp);
        [PreserveSig] int Remove(int i);
        [PreserveSig] int GetIcon(int i, uint flags, out IntPtr picon);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo(
        string pszPath,
        uint dwFileAttributes,
        ref SHFILEINFO psfi,
        uint cbFileInfo,
        uint uFlags);

    [DllImport("shell32.dll", EntryPoint = "#727")]
    private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static BitmapSource? GetIcon(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        lock (Gate)
        {
            if (MemoryCache.TryGetValue(path, out var cached))
            {
                return cached;
            }

            // 1) 磁盘缓存（只读一次并写入）
            var disk = TryLoadFromDisk(path);
            if (disk is not null)
            {
                MemoryCache[path] = disk;
                return disk;
            }

            // 2) 实时提取；失败不缓存（下次可重试）
            var icon = ExtractIcon(path);
            if (icon is null)
            {
                return null;
            }

            MemoryCache[path] = icon;
            TrySaveToDisk(path, icon);
            return icon;
        }
    }

    /// <summary>加载用户指定的自定义图标（图片/ico 直接加载，其他按系统图标提取）。</summary>
    public static BitmapSource? GetCustomIcon(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        try
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".ico")
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(path);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }

            return GetIcon(path);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>清除指定路径的内存与磁盘图标缓存（副本文件内容更新后调用，下次提取新图标）。</summary>
    public static void Invalidate(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        lock (Gate)
        {
            MemoryCache.Remove(path);
            try
            {
                var file = CacheFileFor(path);
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch
            {
                // 删除失败不影响使用
            }
        }
    }

    private static BitmapSource? ExtractIcon(string path)
    {
        try
        {
            var (target, _) = ShortcutResolver.Resolve(path);
            var icon = TryGetJumboIcon(target)
                       ?? TryGetLargeIcon(target)
                       ?? TryGetDefaultIcon();
            return icon is null ? null : TrimTransparent(icon);
        }
        catch
        {
            LogFailure(path);
            return TryGetDefaultIcon();
        }
    }

    /// <summary>
    /// 裁剪图标四周的透明边距。部分程序的大图标（256 画布）中图形只占很小一块，
    /// 直接缩放显示时会显得特别小；裁剪到内容框后即可铺满显示区域。
    /// </summary>
    private static BitmapSource TrimTransparent(BitmapSource source)
    {
        try
        {
            var width = source.PixelWidth;
            var height = source.PixelHeight;
            if (width <= 1 || height <= 1)
            {
                return source;
            }

            var bgra = source.Format == PixelFormats.Bgra32
                ? (BitmapSource)source
                : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            var stride = width * 4;
            var pixels = new byte[stride * height];
            bgra.CopyPixels(pixels, stride, 0);

            var minX = width;
            var minY = height;
            var maxX = -1;
            var maxY = -1;
            for (var y = 0; y < height; y++)
            {
                var row = y * stride;
                for (var x = 0; x < width; x++)
                {
                    if (pixels[row + x * 4 + 3] > 8)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX || maxY < minY)
            {
                return source;
            }

            var contentWidth = maxX - minX + 1;
            var contentHeight = maxY - minY + 1;
            if (contentWidth >= width && contentHeight >= height)
            {
                return source;
            }

            // 留 2% 内边距，避免内容贴边
            var pad = Math.Max(1, (int)Math.Round(Math.Max(contentWidth, contentHeight) * 0.02));
            var cropX = Math.Max(0, minX - pad);
            var cropY = Math.Max(0, minY - pad);
            var cropWidth = Math.Min(width - cropX, contentWidth + pad * 2);
            var cropHeight = Math.Min(height - cropY, contentHeight + pad * 2);
            if (cropWidth >= width && cropHeight >= height)
            {
                return source;
            }

            var cropped = new CroppedBitmap(bgra, new Int32Rect(cropX, cropY, cropWidth, cropHeight));
            cropped.Freeze();
            return cropped;
        }
        catch
        {
            return source;
        }
    }

    private static BitmapSource? TryGetDefaultIcon()
    {
        try
        {
            var info = new SHFILEINFO();
            var result = SHGetFileInfo(
                string.Empty,
                0,
                ref info,
                (uint)Marshal.SizeOf<SHFILEINFO>(),
                SHGFI_ICON | SHGFI_LARGEICON);

            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var bitmap = Imaging.CreateBitmapSourceFromHIcon(
                    info.hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                bitmap.Freeze();
                return bitmap;
            }
            finally
            {
                DestroyIcon(info.hIcon);
            }
        }
        catch
        {
            return null;
        }
    }

    private static void LogFailure(string path)
    {
        try
        {
            Directory.CreateDirectory(IconDirectory);
            File.AppendAllText(
                Path.Combine(IconDirectory, "failed.log"),
                $"{DateTime.Now:O} {path}{Environment.NewLine}");
        }
        catch
        {
            // 忽略
        }
    }

    private static BitmapSource? TryGetJumboIcon(string path)
    {
        try
        {
            var info = new SHFILEINFO();
            var result = SHGetFileInfo(
                path,
                0,
                ref info,
                (uint)Marshal.SizeOf<SHFILEINFO>(),
                SHGFI_SYSICONINDEX);

            if (result == IntPtr.Zero)
            {
                return null;
            }

            var iid = typeof(IImageList).GUID;
            if (SHGetImageList(SHIL_JUMBO, ref iid, out var imageList) != 0 || imageList is null)
            {
                return null;
            }

            if (imageList.GetIcon(info.iIcon, ILD_TRANSPARENT, out var hIcon) != 0 || hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var bitmap = Imaging.CreateBitmapSourceFromHIcon(
                    hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                bitmap.Freeze();
                return bitmap;
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }
        catch
        {
            return null;
        }
    }

    private static BitmapSource? TryGetLargeIcon(string path)
    {
        var info = new SHFILEINFO();
        var result = SHGetFileInfo(
            path,
            0,
            ref info,
            (uint)Marshal.SizeOf<SHFILEINFO>(),
            SHGFI_ICON | SHGFI_LARGEICON);

        if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var bitmap = Imaging.CreateBitmapSourceFromHIcon(
                info.hIcon,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();
            return bitmap;
        }
        finally
        {
            DestroyIcon(info.hIcon);
        }
    }

    // ---------- 磁盘缓存 ----------

    private static string CacheFileFor(string path)
    {
        var hash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(path.ToLowerInvariant())))[..24];
        return Path.Combine(IconDirectory, hash + ".png");
    }

    private static BitmapSource? TryLoadFromDisk(string path)
    {
        try
        {
            var file = CacheFileFor(path);
            if (!File.Exists(file))
            {
                return null;
            }

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(file);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.EndInit();
            bitmap.Freeze();

            // 旧缓存可能带有透明边距：加载时裁剪并回写缓存
            var trimmed = TrimTransparent(bitmap);
            if (!ReferenceEquals(trimmed, bitmap))
            {
                TrySaveToDisk(path, trimmed);
            }

            return trimmed;
        }
        catch
        {
            return null;
        }
    }

    private static void TrySaveToDisk(string path, BitmapSource icon)
    {
        try
        {
            Directory.CreateDirectory(IconDirectory);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(icon));
            using var stream = File.Create(CacheFileFor(path));
            encoder.Save(stream);
        }
        catch
        {
            // 磁盘写入失败不影响使用
        }
    }
}
