using DeskFlow.Features.Settings;
using System.Windows.Media;

namespace DeskFlow.Features.Common;

/// <summary>
/// 主题管理器 — 将 AppTheme 枚举应用到具体的窗口。
/// 控制面板、浮动卡片、侧边栏全部通过此方法统一更新。
///
/// 注意：AllowsTransparency 必须在 XAML 中设置，
/// 不能在窗口显示后通过代码修改。
/// </summary>
public static class ThemeManager
{
    /// <summary>将主题应用到指定的 Window</summary>
    public static void ApplyTheme(Window window, AppTheme theme)
    {
        if (window == null) return;

        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        switch (theme)
        {
            case AppTheme.Black:
                ApplyBlack(window, hwnd);
                break;
            case AppTheme.White:
                ApplyWhite(window, hwnd);
                break;
            case AppTheme.Transparent:
                ApplyTransparent(window, hwnd);
                break;
            case AppTheme.Acrylic:
                ApplyAcrylic(window, hwnd);
                break;
            case AppTheme.Mica:
                ApplyMica(window, hwnd);
                break;
            case AppTheme.LiquidGlass:
            default:
                ApplyLiquidGlass(window, hwnd);
                break;
        }
    }

    private static void ApplyBlack(Window window, IntPtr hwnd)
    {
        window.Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x2D));
        WindowInterop.DisableBackdrop(hwnd);
    }

    private static void ApplyWhite(Window window, IntPtr hwnd)
    {
        window.Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0));
        WindowInterop.DisableBackdrop(hwnd);
    }

    private static void ApplyTransparent(Window window, IntPtr hwnd)
    {
        window.Background = Brushes.Transparent;
        WindowInterop.DisableBackdrop(hwnd);
    }

    private static void ApplyAcrylic(Window window, IntPtr hwnd)
    {
        window.Background = Brushes.Transparent;
        WindowInterop.EnableBestBackdrop(hwnd, acrylic: true);
    }

    private static void ApplyMica(Window window, IntPtr hwnd)
    {
        window.Background = Brushes.Transparent;
        WindowInterop.EnableBestBackdrop(hwnd, acrylic: false);
    }

    private static void ApplyLiquidGlass(Window window, IntPtr hwnd)
    {
        window.Background = new SolidColorBrush(Color.FromArgb(0xB8, 0x1E, 0x1E, 0x2D));
        WindowInterop.EnableBestBackdrop(hwnd, acrylic: true);
    }
}
