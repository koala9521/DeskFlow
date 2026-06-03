using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskFlow.Features.Common;

/// <summary>
/// 图标提取器 — 从 .exe/.lnk 文件中提取真实图标。
/// Phase 2 侧边栏重构的核心依赖。
/// 使用 Win32 SHGetFileInfo API，支持大图标(48x48)和小图标(32x32)。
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
    private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo(
        string pszPath, uint dwFileAttributes,
        ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>从文件路径提取大图标（48x48）</summary>
    public static ImageSource? ExtractLargeIcon(string filePath) =>
        ExtractIcon(filePath, SHGFI_LARGEICON);

    /// <summary>从文件路径提取小图标（32x32）</summary>
    public static ImageSource? ExtractSmallIcon(string filePath) =>
        ExtractIcon(filePath, SHGFI_SMALLICON);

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
            return Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions()
            );
        }
        finally
        {
            DestroyIcon(shinfo.hIcon);
        }
    }
}
