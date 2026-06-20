using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace DeskFlow.Features.Common;

/// <summary>全局热键注册服务。</summary>
public sealed class HotkeyService : IDisposable
{
    private readonly IntPtr _hwnd;
    private readonly HwndSource? _source;
    private readonly Dictionary<int, Action> _handlers = new();
    private int _nextId = 1;

    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;
    private const uint MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public HotkeyService(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    public List<string> ApplyBindings(IEnumerable<(string label, string? hotkey, Action action)> bindings)
    {
        Clear();

        var failures = new List<string>();
        foreach (var (label, hotkey, action) in bindings)
        {
            if (string.IsNullOrWhiteSpace(hotkey))
                continue;

            if (!TryParseHotkey(hotkey, out var modifiers, out var keyCode, out var normalized, out var error))
            {
                failures.Add($"{label}: {error}");
                continue;
            }

            if (!RegisterHotKey(_hwnd, _nextId, modifiers | MOD_NOREPEAT, keyCode))
            {
                failures.Add($"{label}: 无法注册 {normalized}，可能已被其他程序占用");
                continue;
            }

            _handlers[_nextId] = action;
            _nextId++;
        }

        return failures;
    }

    public void Clear()
    {
        foreach (var id in _handlers.Keys.ToList())
            UnregisterHotKey(_hwnd, id);

        _handlers.Clear();
        _nextId = 1;
    }

    public static bool TryNormalizeHotkey(string? input, out string? normalized, out string error)
    {
        if (TryParseHotkey(input, out _, out _, out normalized, out error))
            return true;

        normalized = null;
        return false;
    }

    private static bool TryParseHotkey(
        string? input,
        out uint modifiers,
        out uint keyCode,
        out string normalized,
        out string error)
    {
        modifiers = 0;
        keyCode = 0;
        normalized = "";
        error = "";

        if (string.IsNullOrWhiteSpace(input))
        {
            error = "快捷键为空";
            return false;
        }

        var tokens = input.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length < 2)
        {
            error = "至少需要一个修饰键和一个主键，例如 Ctrl+Alt+1";
            return false;
        }

        var modifierParts = new List<string>();
        string? mainKey = null;

        foreach (var rawToken in tokens)
        {
            var token = rawToken.Trim();
            switch (token.ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= MOD_CONTROL;
                    modifierParts.Add("Ctrl");
                    break;
                case "ALT":
                    modifiers |= MOD_ALT;
                    modifierParts.Add("Alt");
                    break;
                case "SHIFT":
                    modifiers |= MOD_SHIFT;
                    modifierParts.Add("Shift");
                    break;
                case "WIN":
                case "WINDOWS":
                    modifiers |= MOD_WIN;
                    modifierParts.Add("Win");
                    break;
                default:
                    if (mainKey != null)
                    {
                        error = "只支持一个主键";
                        return false;
                    }
                    mainKey = token;
                    break;
            }
        }

        if (modifiers == 0)
        {
            error = "至少需要一个修饰键";
            return false;
        }

        if (mainKey == null || !TryParseVirtualKey(mainKey, out keyCode, out var formattedMainKey))
        {
            error = "主键无效，支持字母、数字、F1-F12、方向键、Enter、Space 等";
            return false;
        }

        normalized = string.Join("+", modifierParts.Distinct(StringComparer.OrdinalIgnoreCase).Append(formattedMainKey));
        return true;
    }

    private static bool TryParseVirtualKey(string token, out uint keyCode, out string formattedKey)
    {
        keyCode = 0;
        formattedKey = token.ToUpperInvariant();

        if (token.Length == 1)
        {
            var ch = char.ToUpperInvariant(token[0]);
            if (ch is >= 'A' and <= 'Z')
            {
                keyCode = ch;
                formattedKey = ch.ToString();
                return true;
            }

            if (ch is >= '0' and <= '9')
            {
                keyCode = ch;
                formattedKey = ch.ToString();
                return true;
            }
        }

        var map = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            ["ENTER"] = 0x0D,
            ["SPACE"] = 0x20,
            ["TAB"] = 0x09,
            ["ESC"] = 0x1B,
            ["ESCAPE"] = 0x1B,
            ["UP"] = 0x26,
            ["DOWN"] = 0x28,
            ["LEFT"] = 0x25,
            ["RIGHT"] = 0x27,
            ["HOME"] = 0x24,
            ["END"] = 0x23,
            ["PAGEUP"] = 0x21,
            ["PAGEDOWN"] = 0x22,
            ["INSERT"] = 0x2D,
            ["DELETE"] = 0x2E,
            ["PLUS"] = 0xBB,
            ["MINUS"] = 0xBD,
        };

        if (map.TryGetValue(token, out keyCode))
        {
            formattedKey = token.Equals("Escape", StringComparison.OrdinalIgnoreCase) ? "Esc" : token.ToUpperInvariant() switch
            {
                "PAGEUP" => "PageUp",
                "PAGEDOWN" => "PageDown",
                _ => char.ToUpperInvariant(token[0]) + token[1..].ToLowerInvariant()
            };
            return true;
        }

        if (token.StartsWith("F", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(token[1..], out var functionIndex)
            && functionIndex is >= 1 and <= 12)
        {
            keyCode = (uint)(0x70 + functionIndex - 1);
            formattedKey = $"F{functionIndex}";
            return true;
        }

        return false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (_handlers.TryGetValue(id, out var action))
            {
                action();
                handled = true;
            }
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Clear();
        _source?.RemoveHook(WndProc);
    }
}
