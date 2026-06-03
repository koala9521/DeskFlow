using DeskFlow.Controls;
using DeskFlow.Features.Cards.Models;
using DeskFlow.Features.Common;
using DeskFlow.Features.Settings;
using DeskFlow.Services;

namespace DeskFlow.Features.Cards;

/// <summary>
/// 卡片管理器 — 负责卡片的创建、展示、关闭生命周期。
/// 从 MainWindow 中提取，让 MainWindow 只关注自己的协调职责。
/// 参考花笺：将逻辑从 UI 代码中分离到独立的 Service/Manager。
/// </summary>
public class CardManager : IDisposable
{
    private readonly List<FloatingCard> _cards = new();
    private readonly ConfigService _configService;
    private readonly FileSyncService _syncService;

    /// <summary>卡片列表发生变更时触发（用于通知 MainWindow 保存配置）</summary>
    public event Action? CardsChanged;

    /// <summary>当前卡片数量</summary>
    public int Count => _cards.Count;

    /// <summary>是否有任意卡片可见</summary>
    public bool AnyVisible => _cards.Any(c => c.IsVisible);

    public CardManager(ConfigService configService, FileSyncService syncService)
    {
        _configService = configService;
        _syncService = syncService;
    }

    /// <summary>从配置加载所有卡片</summary>
    public void LoadFromConfig(List<CardModel> models)
    {
        CloseAll();
        foreach (var model in models)
        {
            CreateFromModel(model);
        }
        DebugLogger.Log($"卡片加载完成 ({_cards.Count} 张)");
    }

    /// <summary>从模型创建卡片窗口</summary>
    public FloatingCard CreateFromModel(CardModel model)
    {
        var card = new FloatingCard(model, _configService, _syncService);
        card.CardClosed += OnCardClosed;
        card.CardChanged += _ => CardsChanged?.Invoke();
        card.Show();
        _cards.Add(card);
        return card;
    }

    /// <summary>交互式创建新卡片</summary>
    public FloatingCard CreateNew(string cardType)
    {
        var model = new CardModel
        {
            Name = cardType == "target" ? "新目标收纳盒" : "新映射收纳盒",
            CardType = cardType,
            SyncMode = cardType == "target" ? "copy" : "none",
            Position = new Position
            {
                X = 100 + (_cards.Count * 30),
                Y = 100 + (_cards.Count * 30)
            }
        };
        return CreateFromModel(model);
    }

    /// <summary>从模型创建卡片并加入配置列表</summary>
    public FloatingCard CreateAndAddToConfig(CardModel model, List<CardModel> configCards)
    {
        configCards.Add(model);
        return CreateFromModel(model);
    }

    /// <summary>切换所有卡片的显示状态</summary>
    public void ToggleVisibility()
    {
        var anyVisible = AnyVisible;
        foreach (var card in _cards)
        {
            if (anyVisible)
                card.Hide();
            else
                card.Show();
        }
    }

    /// <summary>关闭所有卡片</summary>
    public void CloseAll()
    {
        foreach (var card in _cards.ToList())
        {
            card.CardClosed -= OnCardClosed;
            card.Close();
        }
        _cards.Clear();
    }

    /// <summary>重建所有卡片（配置变更后）</summary>
    public void RebuildAll(List<CardModel> models)
    {
        CloseAll();
        LoadFromConfig(models);
    }

    private void OnCardClosed(FloatingCard card)
    {
        _cards.Remove(card);
        CardsChanged?.Invoke();
    }

    public void Dispose()
    {
        CloseAll();
    }
}
