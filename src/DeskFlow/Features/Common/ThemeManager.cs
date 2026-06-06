using DeskFlow.Features.Settings;
using System.Windows.Media;

namespace DeskFlow.Features.Common;

/// <summary>
/// 主题管理器 — 将 AppTheme 枚举 + 强调色应用到具体的窗口。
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

    /// <summary>更新全局强调色（替换 Application 资源中的 AccentBrush）</summary>
    public static void ApplyAccentColor(string accentColorHex)
    {
        if (string.IsNullOrWhiteSpace(accentColorHex) || !accentColorHex.StartsWith("#"))
            return;

        try
        {
            var color = (Color)ColorConverter.ConvertFromString(accentColorHex);
            var softColor = Color.FromArgb((byte)45, color.R, color.G, color.B);
            var hoverColor = Color.FromArgb(
                color.A,
                (byte)Math.Min(255, color.R + 30),
                (byte)Math.Min(255, color.G + 30),
                (byte)Math.Min(255, color.B + 30)
            );

            var resources = Application.Current.Resources;
            resources["AccentBrush"] = new SolidColorBrush(color);
            resources["AccentSoftBrush"] = new SolidColorBrush(softColor);
            resources["AccentHoverBrush"] = new SolidColorBrush(hoverColor);
        }
        catch
        {
            // 颜色格式错误，忽略
        }
    }

    /// <summary>应用主题 + 强调色到所有已打开窗口</summary>
    public static void ApplyToAllWindows(AppTheme theme, string accentColor)
    {
        // 先更新全局资源中的强调色
        ApplyAccentColor(accentColor);

        // 重新应用主题到所有已打开窗口
        foreach (Window window in Application.Current.Windows)
        {
            if (window.IsLoaded)
                ApplyTheme(window, theme);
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
