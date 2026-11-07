using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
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
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HiminnWorkspace",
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

    private static BitmapSource? ExtractIcon(string path)
    {
        var target = ResolveIconTarget(path);
        if (string.IsNullOrWhiteSpace(target))
        {
            return null;
        }

        // 1) 256px：系统图标 Jumbo 列表
        var jumbo = TryGetJumboIcon(target);
        if (jumbo is not null)
        {
            return jumbo;
        }

        // 2) 回退 32px
        return TryGetLargeIcon(target);
    }

    /// <summary>快捷方式解析为原始目标（避免快捷方式角标）；.url 用其 IconFile。</summary>
    private static string? ResolveIconTarget(string path)
    {
        try
        {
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
                        return target;
                    }
                }

                return path;
            }

            if (ext == ".url")
            {
                foreach (var line in File.ReadAllLines(path))
                {
                    if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
                    {
                        var iconFile = line["IconFile=".Length..].Trim();
                        if (!string.IsNullOrWhiteSpace(iconFile))
                        {
                            iconFile = Environment.ExpandEnvironmentVariables(iconFile);
                            if (File.Exists(iconFile))
                            {
                                return iconFile;
                            }
                        }
                    }
                }

                return path;
            }

            return path;
        }
        catch
        {
            return path;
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
            return bitmap;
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
