using System.Runtime.InteropServices;

namespace DeskFlow.Native;

/// <summary>Windows API P/Invoke 封装 — 毛玻璃、窗口效果</summary>
public static class WindowInterop
{
    #region DwmSetWindowAttribute (Windows 10/11 毛玻璃)

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_MICA_EFFECT = 1029;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

    // System Backdrop Types
    private const int DWMSBT_AUTO = 0;
    private const int DWMSBT_MAINWINDOW = 1;   // Mica
    private const int DWMSBT_TABBEDWINDOW = 2;  // Mica Alt
    private const int DWMSBT_ACRYLIC = 3;       // Acrylic

    /// <summary>启用 Mica 效果（Windows 11）</summary>
    public static void EnableMica(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int backdrop = DWMSBT_MAINWINDOW;
        DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
    }

    /// <summary>启用 Acrylic 效果（Windows 11 22H2+）</summary>
    public static void EnableAcrylic(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int backdrop = DWMSBT_ACRYLIC;
        DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
    }

    /// <summary>启用深色标题栏</summary>
    public static void EnableDarkMode(IntPtr hwnd, bool enable)
    {
        if (hwnd == IntPtr.Zero) return;
        int value = enable ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
    }

    #endregion

    #region SetWindowCompositionAttribute (Windows 10 Acrylic 备用方案)

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    private const int WCA_ACCENT_POLICY = 19;

    // AccentState
    private const int ACCENT_DISABLED = 0;
    private const int ACCENT_ENABLE_GRADIENT = 1;
    private const int ACCENT_ENABLE_TRANSPARENTGRADIENT = 2;
    private const int ACCENT_ENABLE_BLURBEHIND = 3;
    private const int ACCENT_ENABLE_ACRYLICBLUR = 4;
    private const int ACCENT_ENABLE_HOSTBACKDROP = 5;

    /// <summary>启用 Windows 10 风格的 Acrylic Blur（兼容方案）</summary>
    public static void EnableWin10Acrylic(IntPtr hwnd, byte alpha = 0x40)
    {
        if (hwnd == IntPtr.Zero) return;

        var accent = new AccentPolicy
        {
            AccentState = ACCENT_ENABLE_ACRYLICBLUR,
            GradientColor = (alpha << 24) | 0xFFFFFF // 透明度在前
        };

        var accentStructSize = Marshal.SizeOf(accent);
        var accentPtr = Marshal.AllocHGlobal(accentStructSize);
        Marshal.StructureToPtr(accent, accentPtr, false);

        var data = new WindowCompositionAttributeData
        {
            Attribute = WCA_ACCENT_POLICY,
            Data = accentPtr,
            SizeOfData = accentStructSize
        };

        SetWindowCompositionAttribute(hwnd, ref data);

        Marshal.FreeHGlobal(accentPtr);
    }

    #endregion

    #region 窗口扩展帧 (旧版毛玻璃)

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    /// <summary>扩展 Aero 玻璃效果到整个窗口</summary>
    public static void ExtendFrame(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(hwnd, ref margins);
    }

    #endregion

    #region 辅助工具

    /// <summary>自动选择最佳毛玻璃效果</summary>
    public static void EnableBestBackdrop(IntPtr hwnd, bool acrylic = false)
    {
        if (hwnd == IntPtr.Zero) return;

        var osVersion = Environment.OSVersion.Version;

        // Windows 11 22H2+ (build 22621+)
        if (osVersion.Build >= 22621)
        {
            if (acrylic)
                EnableAcrylic(hwnd);
            else
                EnableMica(hwnd);
        }
        // Windows 11 21H2 (build 22000)
        else if (osVersion.Build >= 22000)
        {
            // Mica via DWMWA_MICA_EFFECT
            int mica = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_MICA_EFFECT, ref mica, sizeof(int));
        }
        // Windows 10 (build 10240+)
        else if (osVersion.Build >= 10240)
        {
            EnableWin10Acrylic(hwnd);
        }
        // 旧版本 Windows — 使用 Aero Glass
        else
        {
            ExtendFrame(hwnd);
        }
    }

    #endregion

    #region 窗口圆角 (Windows 11)

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const int DWMWCP_ROUNDSMALL = 1;
    private const int DWMWCP_DONOTROUND = 0;

    /// <summary>设置窗口圆角</summary>
    public static void SetRoundCorners(IntPtr hwnd, bool small = false)
    {
        if (hwnd == IntPtr.Zero) return;
        int preference = small ? DWMWCP_ROUNDSMALL : DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
    }

    #endregion

    #region 窗口置顶

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr hwndInsertAfter, int x, int y, int cx, int cy, uint flags);

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    public static void SetTopmost(IntPtr hwnd, bool topmost)
    {
        SetWindowPos(hwnd, topmost ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    #endregion

    #region 屏幕信息

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    /// <summary>获取当前鼠标所在的屏幕</summary>
    public static System.Windows.Rect GetCursorScreenBounds()
    {
        GetCursorPos(out var pt);
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            var bounds = screen.Bounds;
            if (pt.X >= bounds.Left && pt.X <= bounds.Right &&
                pt.Y >= bounds.Top && pt.Y <= bounds.Bottom)
            {
                return new System.Windows.Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
            }
        }
        // 回退到主屏幕
        var primary = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        return new System.Windows.Rect(primary.Left, primary.Top, primary.Width, primary.Height);
    }

    #endregion
}
