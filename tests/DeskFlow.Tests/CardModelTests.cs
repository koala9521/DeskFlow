using DeskFlow.Features.Cards.Models;

namespace DeskFlow.Tests;

/// <summary>
/// CardModel / CardItem 单元测试。
/// 参考花笺：测试工具函数和边界情况，保证核心逻辑正确。
/// </summary>
public class CardModelTests
{
    [Fact]
    public void CardModel_Default_IsMapping()
    {
        var card = new CardModel();
        Assert.Equal("mapping", card.CardType);
        Assert.True(card.IsMapped);
        Assert.False(card.IsTarget);
    }

    [Fact]
    public void CardModel_WithTargetType_IsTarget()
    {
        var card = new CardModel { CardType = "target" };
        Assert.True(card.IsTarget);
        Assert.False(card.IsMapped);
    }

    [Fact]
    public void CardModel_WithTempType_IsTemp()
    {
        var card = new CardModel { CardType = "temp" };
        Assert.True(card.IsTemp);
        Assert.False(card.IsMapped);
        Assert.False(card.IsTarget);
    }

    [Fact]
    public void CardModel_IsBound_ReturnsFalse_WhenNoBindPath()
    {
        var card = new CardModel { CardType = "target" };
        Assert.False(card.IsBound);
    }

    [Fact]
    public void CardModel_IsBound_ReturnsFalse_WhenBindPathNotExists()
    {
        var card = new CardModel
        {
            CardType = "target",
            BindPath = @"X:\NonExistent\Path"
        };
        Assert.False(card.IsBound);
    }

    [Fact]
    public void CardModel_Default_PositionIsSet()
    {
        var card = new CardModel();
        Assert.NotNull(card.Position);
        Assert.Equal(100, card.Position.X);
        Assert.Equal(100, card.Position.Y);
    }

    [Fact]
    public void CardModel_Default_HasEmptyItems()
    {
        var card = new CardModel();
        Assert.NotNull(card.Items);
        Assert.Empty(card.Items);
    }

    [Fact]
    public void CardModel_DefaultAppearance_IsSingleColorGlass()
    {
        var card = new CardModel();
        Assert.Equal("#2563EB", card.AccentColor);
        Assert.Equal("glass", card.AppearanceStyle);
    }

    [Fact]
    public void CardModel_HasUniqueId()
    {
        var card1 = new CardModel();
        var card2 = new CardModel();
        Assert.NotEqual(card1.Id, card2.Id);
    }
}

public class CardItemTests
{
    [Fact]
    public void FromUrl_CreatesUrlItem()
    {
        var item = CardItem.FromUrl("GitHub", "https://github.com");
        Assert.Equal("url", item.Type);
        Assert.Equal("GitHub", item.Name);
        Assert.Equal("https://github.com", item.Url);
    }

    [Fact]
    public void CardItem_Separator_IsDetected()
    {
        var item = new CardItem { Type = "separator", Name = "---" };
        Assert.True(item.IsSeparator);
    }

    [Fact]
    public void CardItem_Shortcut_IsNotSeparator()
    {
        var item = new CardItem { Type = "shortcut", Name = "Test" };
        Assert.False(item.IsSeparator);
    }
}

public class PositionTests
{
    [Fact]
    public void Position_DefaultValues()
    {
        var pos = new Position();
        Assert.Equal(100, pos.X);
        Assert.Equal(100, pos.Y);
    }

    [Fact]
    public void Position_CanUpdate()
    {
        var pos = new Position { X = 500, Y = 300 };
        Assert.Equal(500, pos.X);
        Assert.Equal(300, pos.Y);
    }
}

public class CardSizeTests
{
    [Fact]
    public void Size_DefaultValues()
    {
        var size = new DeskFlow.Features.Cards.Models.Size();
        Assert.Equal(320, size.Width);
        Assert.Equal(280, size.Height);
    }
}
