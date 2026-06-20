using System.Runtime.InteropServices;

namespace DeskFlow.Features.Common;

/// <summary>Windows API P/Invoke 封装 — 毛玻璃、窗口效果</summary>
public static class WindowInterop
{
    #region DwmSetWindowAttribute (Windows 10/11 毛玻璃)

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_MICA_EFFECT = 1029;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

    private const int DWMSBT_AUTO = 0;
    private const int DWMSBT_MAINWINDOW = 1;   // Mica
    private const int DWMSBT_TABBEDWINDOW = 2;  // Mica Alt
    private const int DWMSBT_ACRYLIC = 3;       // Acrylic

    public static void EnableMica(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int backdrop = DWMSBT_MAINWINDOW;
        DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
    }

    public static void EnableAcrylic(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int backdrop = DWMSBT_ACRYLIC;
        DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
    }

    public static void EnableDarkMode(IntPtr hwnd, bool enable)
    {
        if (hwnd == IntPtr.Zero) return;
        int value = enable ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
    }

    #endregion

    #region SetWindowCompositionAttribute (Windows 10 Acrylic 备用)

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
    private const int ACCENT_ENABLE_ACRYLICBLUR = 4;

    public static void EnableWin10Acrylic(IntPtr hwnd, byte alpha = 0x40)
    {
        if (hwnd == IntPtr.Zero) return;

        var accent = new AccentPolicy
        {
            AccentState = ACCENT_ENABLE_ACRYLICBLUR,
            GradientColor = (alpha << 24) | 0xFFFFFF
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

    #region Aero Glass (旧版)

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins { public int Left, Right, Top, Bottom; }

    public static void ExtendFrame(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(hwnd, ref margins);
    }

    #endregion

    #region 自动选择毛玻璃

    public static void EnableBestBackdrop(IntPtr hwnd, bool acrylic = false)
    {
        if (hwnd == IntPtr.Zero) return;
        var build = Environment.OSVersion.Version.Build;

        if (build >= 22621) // Windows 11 22H2+
        {
            if (acrylic) EnableAcrylic(hwnd); else EnableMica(hwnd);
        }
        else if (build >= 22000) // Windows 11 21H2
        {
            int mica = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_MICA_EFFECT, ref mica, sizeof(int));
        }
        else if (build >= 10240) // Windows 10
        {
            EnableWin10Acrylic(hwnd);
        }
        else
        {
            ExtendFrame(hwnd);
        }
    }

    /// <summary>关闭 DWM 背景效果，恢复纯色背景</summary>
    public static void DisableBackdrop(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int backdrop = DWMSBT_AUTO;
        DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
    }

    #endregion

    #region 窗口圆角

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const int DWMWCP_ROUNDSMALL = 1;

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
    private struct Point { public int X, Y; }

    public static System.Windows.Rect GetCursorScreenBounds()
    {
        GetCursorPos(out var pt);
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            if (pt.X >= screen.Bounds.Left && pt.X <= screen.Bounds.Right &&
                pt.Y >= screen.Bounds.Top && pt.Y <= screen.Bounds.Bottom)
            {
                return new System.Windows.Rect(screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Width, screen.Bounds.Height);
            }
        }
        var primary = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        return new System.Windows.Rect(primary.Left, primary.Top, primary.Width, primary.Height);
    }

    public static System.Windows.Rect GetNearestScreenBounds(double left, double top, double width, double height)
    {
        var windowRect = new System.Drawing.Rectangle(
            (int)Math.Round(left),
            (int)Math.Round(top),
            Math.Max(1, (int)Math.Round(width)),
            Math.Max(1, (int)Math.Round(height)));

        var screen = System.Windows.Forms.Screen.FromRectangle(windowRect);
        var bounds = screen.Bounds;
        return new System.Windows.Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
    }

    #endregion
}
