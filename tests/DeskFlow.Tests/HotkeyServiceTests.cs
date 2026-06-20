using DeskFlow.Features.Common;

namespace DeskFlow.Tests;

public class HotkeyServiceTests
{
    [Theory]
    [InlineData("ctrl+alt+1", "Ctrl+Alt+1")]
    [InlineData("Win+shift+p", "Win+Shift+P")]
    [InlineData("Ctrl+PageDown", "Ctrl+PageDown")]
    public void TryNormalizeHotkey_NormalizesSupportedValues(string input, string expected)
    {
        var ok = HotkeyService.TryNormalizeHotkey(input, out var normalized, out var error);

        Assert.True(ok, error);
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("P")]
    [InlineData("Ctrl+Alt+Shift+Win")]
    [InlineData("Ctrl+Alt+Mouse1")]
    public void TryNormalizeHotkey_RejectsInvalidValues(string input)
    {
        var ok = HotkeyService.TryNormalizeHotkey(input, out _, out _);

        Assert.False(ok);
    }
}
