using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskFlow.Features.Common;

/// <summary>
/// 图标提取器 — 从 .exe/.lnk 文件中提取高质量真实图标。
/// 支持小图标(16x16)、大图标(32x32)和超大图标(256x256, via Shell Image List)。
/// </summary>
public static class IconExtractor
{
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

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const uint SHGFI_SYSICONINDEX = 0x000004000;
    private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo(
        string pszPath, uint dwFileAttributes,
        ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    // ---- Jumbo/ExtraLarge icon: SHGetImageList + IImageList ----
    private const uint SHIL_EXTRALARGE = 0x2;  // 48x48 (on 96dpi)
    private const uint SHIL_JUMBO = 0x4;       // 256x256 (Vista+)

    [DllImport("shell32.dll", PreserveSig = false)]
    private static extern void SHGetImageList(uint iImageList, ref Guid riid, out IImageList ppv);

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
    private interface IImageList
    {
        [PreserveSig]
        int GetIcon(int index, int flags, out IntPtr phicon);
        // other methods omitted — we only need GetIcon
    }

    // SHGetImageList returns IID_IImageList
    private static readonly Guid IID_IImageList = new("46EB5926-582E-4017-9FDF-E8998DAA0950");

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo_NoIcon(
        string pszPath, uint dwFileAttributes,
        ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    /// <summary>从文件路径提取大图标（32x32 原生）—— 推荐用于侧边栏</summary>
    public static ImageSource? ExtractLargeIcon(string filePath) =>
        ExtractIcon(filePath, SHGFI_LARGEICON);

    /// <summary>从文件路径提取小图标（16x16）</summary>
    public static ImageSource? ExtractSmallIcon(string filePath) =>
        ExtractIcon(filePath, SHGFI_SMALLICON);

    /// <summary>从文件路径提取超大图标（48x48 原生）</summary>
    public static ImageSource? ExtractExtraLargeIcon(string filePath) =>
        ExtractJumboIcon(filePath, SHIL_EXTRALARGE);

    /// <summary>从文件路径提取 Jumbo 图标（256x256，高 DPI 下更大）</summary>
    public static ImageSource? ExtractJumboIcon(string filePath)
    {
        return ExtractJumboIcon(filePath, SHIL_JUMBO);
    }

    /// <summary>从文件路径提取指定大小的图标</summary>
    private static ImageSource? ExtractIcon(string filePath, uint iconSize)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        if (!File.Exists(filePath) && !Directory.Exists(filePath)) return null;

        var shinfo = new SHFILEINFO();
        var result = SHGetFileInfo(
            filePath, FILE_ATTRIBUTE_NORMAL,
            ref shinfo, (uint)Marshal.SizeOf(shinfo),
            SHGFI_ICON | iconSize
        );

        if (result == IntPtr.Zero || shinfo.hIcon == IntPtr.Zero)
            return null;

        try
        {
            using var icon = Icon.FromHandle(shinfo.hIcon);
            var bitmapSource = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions()
            );
            bitmapSource.Freeze(); // 跨线程安全 + 性能优化
            return bitmapSource;
        }
        finally
        {
            DestroyIcon(shinfo.hIcon);
        }
    }

    /// <summary>通过 Shell Image List 提取大尺寸图标（更高质量）</summary>
    private static ImageSource? ExtractJumboIcon(string filePath, uint imageListSize)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        if (!File.Exists(filePath) && !Directory.Exists(filePath)) return null;

        try
        {
            // 获取文件的系统图标索引
            var shinfo = new SHFILEINFO();
            var result = SHGetFileInfo(
                filePath, FILE_ATTRIBUTE_NORMAL,
                ref shinfo, (uint)Marshal.SizeOf(shinfo),
                SHGFI_ICON | SHGFI_SYSICONINDEX | SHGFI_LARGEICON
            );

            if (result == IntPtr.Zero)
                return null;

            int iconIndex = shinfo.iIcon;
            if (shinfo.hIcon != IntPtr.Zero)
                DestroyIcon(shinfo.hIcon); // 释放临时图标，仅保留索引

            // 从系统 Image List 获取指定尺寸图标
            var guid = IID_IImageList; // 局部变量，避免 static readonly 作为 ref
            SHGetImageList(imageListSize, ref guid, out var imageList);

            IntPtr hIconJumbo;
            int hr = imageList.GetIcon(iconIndex, 0, out hIconJumbo);
            if (hr != 0 || hIconJumbo == IntPtr.Zero)
                return ExtractLargeIcon(filePath);

            using var icon = Icon.FromHandle(hIconJumbo);
            var bitmapSource = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions()
            );
            bitmapSource.Freeze();
            return bitmapSource;
        }
        catch
        {
            return ExtractLargeIcon(filePath);
        }
    }
}
