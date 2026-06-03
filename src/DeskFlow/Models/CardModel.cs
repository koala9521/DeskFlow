using System.Text.Json.Serialization;

namespace DeskFlow.Models;

/// <summary>卡片数据模型</summary>
public class CardModel
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];

    /// <summary>卡片名称</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "新建收纳盒";

    /// <summary>卡片类型：mapping | target</summary>
    [JsonPropertyName("cardType")]
    public string CardType { get; set; } = "mapping";

    /// <summary>目标收纳盒绑定的物理目录路径</summary>
    [JsonPropertyName("bindPath")]
    public string? BindPath { get; set; }

    /// <summary>拖入文件时的同步模式：none | copy | move</summary>
    [JsonPropertyName("syncMode")]
    public string SyncMode { get; set; } = "none";

    [JsonPropertyName("position")]
    public Position Position { get; set; } = new();

    [JsonPropertyName("size")]
    public Size Size { get; set; } = new() { Width = 320, Height = 280 };

    [JsonPropertyName("opacity")]
    public double Opacity { get; set; } = 0.78;

    /// <summary>是否启用毛玻璃效果</summary>
    [JsonPropertyName("acrylic")]
    public bool Acrylic { get; set; } = true;

    [JsonPropertyName("collapsed")]
    public bool Collapsed { get; set; }

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = new();

    [JsonPropertyName("items")]
    public List<CardItem> Items { get; set; } = new();

    [JsonIgnore]
    public bool IsTarget => CardType == "target";

    [JsonIgnore]
    public bool IsMapped => CardType == "mapping";

    /// <summary>是否绑定了一个有效目录</summary>
    [JsonIgnore]
    public bool IsBound => IsTarget && !string.IsNullOrWhiteSpace(BindPath) && Directory.Exists(BindPath);
}

public class Position
{
    [JsonPropertyName("x")]
    public double X { get; set; } = 100;

    [JsonPropertyName("y")]
    public double Y { get; set; } = 100;
}

public class Size
{
    [JsonPropertyName("width")]
    public double Width { get; set; } = 320;

    [JsonPropertyName("height")]
    public double Height { get; set; } = 280;
}
