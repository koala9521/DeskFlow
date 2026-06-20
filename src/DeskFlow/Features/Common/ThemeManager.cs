using DeskFlow.Features.Settings;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DeskFlow.Features.Common;

/// <summary>
/// 全局主题管理器。
/// 负责两件核心事情：
/// 1. 把主题对应的窗口材质和背景效果应用到具体窗口。
/// 2. 把强调色、文本色、边框色等资源同步到全局 ResourceDictionary。
/// </summary>
public static class ThemeManager
{
    private static readonly Color DefaultAccent = ParseColor("#2563EB");
    private static readonly Color DefaultBackground = ParseColor("#14141E");
    private static readonly Color DefaultCard = ParseColor("#1E1E2D");
    private static readonly Color DefaultText = ParseColor("#E8E8F0");
    private static readonly Color DefaultTextSecondary = ParseColor("#9AA1B3");
    private static readonly Color DefaultBorder = Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF);
    private static readonly Color DefaultBorderHover = Color.FromArgb(0x3A, 0xFF, 0xFF, 0xFF);

    /// <summary>
    /// 把窗口级主题效果应用到单个窗口。
    /// 这里主要处理背景、暗色模式和 DWM 背景材质。
    /// </summary>
    public static void ApplyTheme(Window window, AppTheme theme)
    {
        ArgumentNullException.ThrowIfNull(window);

        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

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

    /// <summary>
    /// 更新全局强调色相关笔刷。
    /// 除主强调色外，也同时生成柔和色和悬停色。
    /// </summary>
    public static void ApplyAccentColor(string accentColorHex)
    {
        if (string.IsNullOrWhiteSpace(accentColorHex) || !accentColorHex.StartsWith('#'))
            return;

        try
        {
            var color = ParseColor(accentColorHex);
            var softColor = Color.FromArgb(45, color.R, color.G, color.B);
            var hoverColor = Color.FromArgb(
                color.A,
                (byte)Math.Min(255, color.R + 30),
                (byte)Math.Min(255, color.G + 30),
                (byte)Math.Min(255, color.B + 30));

            var resources = Application.Current.Resources;
            UpdateBrush(resources, "AccentBrush", color);
            UpdateBrush(resources, "AccentSoftBrush", softColor);
            UpdateBrush(resources, "AccentHoverBrush", hoverColor);
            resources["LGAccent"] = color;
            resources["LGAccentSoft"] = softColor;
            resources["LGAccentHover"] = hoverColor;
        }
        catch
        {
        }
    }

    /// <summary>
    /// 把主题与强调色一次性应用到全部已打开窗口。
    /// 这是设置面板即时预览和保存后刷新时最常走的入口。
    /// </summary>
    public static void ApplyToAllWindows(AppTheme theme, string accentColor)
    {
        ApplyAccentColor(accentColor);
        ApplyPalette(theme);

        foreach (Window window in Application.Current.Windows)
        {
            if (window.IsLoaded)
                ApplyTheme(window, theme);
        }
    }

    private static void ApplyBlack(Window window, IntPtr hwnd)
    {
        window.Background = (Brush)Application.Current.Resources["BgCardBrush"];
        WindowInterop.DisableBackdrop(hwnd);
        WindowInterop.EnableDarkMode(hwnd, true);
    }

    private static void ApplyWhite(Window window, IntPtr hwnd)
    {
        window.Background = (Brush)Application.Current.Resources["BgCardBrush"];
        WindowInterop.DisableBackdrop(hwnd);
        WindowInterop.EnableDarkMode(hwnd, false);
    }

    private static void ApplyTransparent(Window window, IntPtr hwnd)
    {
        window.Background = Brushes.Transparent;
        WindowInterop.DisableBackdrop(hwnd);
        WindowInterop.EnableDarkMode(hwnd, true);
    }

    private static void ApplyAcrylic(Window window, IntPtr hwnd)
    {
        window.Background = Brushes.Transparent;
        WindowInterop.EnableBestBackdrop(hwnd, acrylic: true);
        WindowInterop.EnableDarkMode(hwnd, true);
    }

    private static void ApplyMica(Window window, IntPtr hwnd)
    {
        window.Background = Brushes.Transparent;
        WindowInterop.EnableBestBackdrop(hwnd, acrylic: false);
        WindowInterop.EnableDarkMode(hwnd, true);
    }

    private static void ApplyLiquidGlass(Window window, IntPtr hwnd)
    {
        window.Background = (Brush)Application.Current.Resources["BgCardBrush"];
        WindowInterop.EnableBestBackdrop(hwnd, acrylic: true);
        WindowInterop.EnableDarkMode(hwnd, true);
    }

    /// <summary>
    /// 依据主题生成一组统一的界面调色板。
    /// 和 ApplyTheme 的区别是：
    /// ApplyTheme 处理“窗口材质”，这里处理“界面资源色”。
    /// </summary>
    private static void ApplyPalette(AppTheme theme)
    {
        var resources = Application.Current.Resources;
        var accent = resources["AccentBrush"] is SolidColorBrush accentBrush
            ? accentBrush.Color
            : DefaultAccent;

        var palette = theme switch
        {
            AppTheme.White => new ThemePalette(
                BgBase: ParseColor("#F4F6FB"),
                BgCard: ParseColor("#FFFFFFFF"),
                Text: ParseColor("#1F2937"),
                TextSecondary: ParseColor("#5B6475"),
                Border: Color.FromArgb(0x26, 0x1F, 0x29, 0x37),
                BorderHover: Color.FromArgb(0x40, 0x1F, 0x29, 0x37),
                WindowSubtleAlpha: 0x1A),
            AppTheme.Transparent => new ThemePalette(
                BgBase: ParseColor("#10131A"),
                BgCard: Color.FromArgb(0x72, 0x18, 0x1C, 0x24),
                Text: DefaultText,
                TextSecondary: ParseColor("#A5AEC3"),
                Border: Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF),
                BorderHover: Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF),
                WindowSubtleAlpha: 0x2A),
            AppTheme.Acrylic => new ThemePalette(
                BgBase: ParseColor("#0F1420"),
                BgCard: Color.FromArgb(0xD6, 0x18, 0x1E, 0x2A),
                Text: DefaultText,
                TextSecondary: ParseColor("#AAB3C6"),
                Border: Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF),
                BorderHover: Color.FromArgb(0x48, 0xFF, 0xFF, 0xFF),
                WindowSubtleAlpha: 0x30),
            AppTheme.Mica => new ThemePalette(
                BgBase: ParseColor("#111827"),
                BgCard: Color.FromArgb(0xE2, 0x17, 0x1D, 0x29),
                Text: DefaultText,
                TextSecondary: ParseColor("#AAB2C5"),
                Border: Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF),
                BorderHover: Color.FromArgb(0x44, 0xFF, 0xFF, 0xFF),
                WindowSubtleAlpha: 0x34),
            AppTheme.LiquidGlass => new ThemePalette(
                BgBase: ParseColor("#101520"),
                BgCard: Color.FromArgb(0xD8, 0x1A, 0x20, 0x2D),
                Text: DefaultText,
                TextSecondary: ParseColor("#A7B0C4"),
                Border: Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF),
                BorderHover: Color.FromArgb(0x4A, 0xFF, 0xFF, 0xFF),
                WindowSubtleAlpha: 0x34),
            _ => new ThemePalette(
                BgBase: DefaultBackground,
                BgCard: DefaultCard,
                Text: DefaultText,
                TextSecondary: DefaultTextSecondary,
                Border: DefaultBorder,
                BorderHover: DefaultBorderHover,
                WindowSubtleAlpha: 0x24)
        };

        UpdateBrush(resources, "BgBaseBrush", palette.BgBase);
        UpdateBrush(resources, "BgCardBrush", palette.BgCard);
        UpdateBrush(resources, "TextPrimaryBrush", palette.Text);
        UpdateBrush(resources, "TextSecondaryBrush", palette.TextSecondary);
        UpdateBrush(resources, "BorderBrush", palette.Border);
        UpdateBrush(resources, "BorderHoverBrush", palette.BorderHover);
        UpdateBrush(resources, "WindowSurfaceBrush", palette.BgCard);
        UpdateBrush(resources, "WindowPanelBrush", Color.FromArgb(
            palette.BgCard.A,
            palette.BgBase.R,
            palette.BgBase.G,
            palette.BgBase.B));
        UpdateBrush(resources, "WindowSubtleBrush", Color.FromArgb(
            palette.WindowSubtleAlpha,
            accent.R,
            accent.G,
            accent.B));
    }

    /// <summary>
    /// 更新资源字典中的画刷。
    /// 如果现有画刷未冻结，则直接改颜色以保持绑定稳定；
    /// 如果画刷已冻结，则替换成新的实例，避免启动期只读异常。
    /// </summary>
    private static void UpdateBrush(ResourceDictionary resources, string key, Color color)
    {
        if (resources[key] is SolidColorBrush brush)
        {
            if (!brush.IsFrozen)
            {
                brush.Color = color;
                return;
            }
        }

        resources[key] = new SolidColorBrush(color);
    }

    private static Color ParseColor(string value) => (Color)ColorConverter.ConvertFromString(value);

    private readonly record struct ThemePalette(
        Color BgBase,
        Color BgCard,
        Color Text,
        Color TextSecondary,
        Color Border,
        Color BorderHover,
        byte WindowSubtleAlpha);
}
