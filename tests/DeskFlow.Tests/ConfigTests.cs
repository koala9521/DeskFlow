using DeskFlow.Features.Settings;

namespace DeskFlow.Tests;

/// <summary>
/// DeskFlowConfig 单元测试。
/// 验证默认配置的完整性和正确性。
/// </summary>
public class ConfigTests
{
    [Fact]
    public void CreateDefault_HasTwoCards()
    {
        var config = DeskFlowConfig.CreateDefault();
        Assert.Equal(2, config.Cards.Count);
    }

    [Fact]
    public void CreateDefault_DevCard_HasItems()
    {
        var config = DeskFlowConfig.CreateDefault();
        var devCard = config.Cards.Find(c => c.Id == "card_dev");
        Assert.NotNull(devCard);
        Assert.NotEmpty(devCard.Items);
    }

    [Fact]
    public void CreateDefault_DocCard_IsTarget()
    {
        var config = DeskFlowConfig.CreateDefault();
        var docCard = config.Cards.Find(c => c.Id == "card_doc");
        Assert.NotNull(docCard);
        Assert.True(docCard.IsTarget);
        Assert.Equal("copy", docCard.SyncMode);
    }

    [Fact]
    public void CreateDefault_HasDockBar()
    {
        var config = DeskFlowConfig.CreateDefault();
        Assert.NotNull(config.DockBar);
        Assert.NotEmpty(config.DockBar.Items);
    }

    [Fact]
    public void CreateDefault_HasWorkspace()
    {
        var config = DeskFlowConfig.CreateDefault();
        Assert.NotEmpty(config.Workspaces);
        Assert.Equal("ws_main", config.Workspaces[0].Id);
    }

    [Fact]
    public void CreateDefault_Settings_AreSet()
    {
        var config = DeskFlowConfig.CreateDefault();
        Assert.Equal("liquid-glass", config.Settings.Theme);
        Assert.Equal("#2563EB", config.Settings.AccentColor);
        Assert.Equal(DeskFlowConfig.CurrentVersion, config.Version);
        Assert.Null(config.Settings.OpenPanelHotkey);
        Assert.Null(config.Settings.ToggleCardsHotkey);
        Assert.All(config.DockBar.Items, item => Assert.True(string.IsNullOrWhiteSpace(item.Hotkey)));
    }

    [Fact]
    public void MigrateLoadedConfig_UpgradesLegacyDefaultsAndUnsupportedHotkeys()
    {
        var config = DeskFlowConfig.CreateDefault();
        config.Version = 2;
        config.Settings.AccentColor = "#8B5CF6";
        config.Settings.OpenPanelHotkey = "CapsLock+1";
        config.Settings.ToggleCardsHotkey = " ctrl+alt+2 ";
        config.DockBar.Items[0].Hotkey = "CapsLock+2";
        config.DockBar.Items[1].Hotkey = "win+shift+t";

        var changed = ConfigService.MigrateLoadedConfig(config);

        Assert.True(changed);
        Assert.Equal(DeskFlowConfig.CurrentVersion, config.Version);
        Assert.Equal("#2563EB", config.Settings.AccentColor);
        Assert.Null(config.Settings.OpenPanelHotkey);
        Assert.Equal("Ctrl+Alt+2", config.Settings.ToggleCardsHotkey);
        Assert.Null(config.DockBar.Items[0].Hotkey);
        Assert.Equal("Win+Shift+T", config.DockBar.Items[1].Hotkey);
    }

    [Fact]
    public void MigrateLoadedConfig_LeavesCurrentConfigUntouched()
    {
        var config = DeskFlowConfig.CreateDefault();

        var changed = ConfigService.MigrateLoadedConfig(config);

        Assert.False(changed);
        Assert.Equal(DeskFlowConfig.CurrentVersion, config.Version);
        Assert.Equal("#2563EB", config.Settings.AccentColor);
    }
}
