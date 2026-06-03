namespace DeskFlow.Models;

/// <summary>卡片类型</summary>
public enum CardType
{
    /// <summary>映射收纳盒 — 不搬文件，只建链接引用</summary>
    Mapping,

    /// <summary>目标收纳盒 — 绑定真实文件夹，双向同步</summary>
    Target
}

/// <summary>拖入文件时的同步模式</summary>
public enum SyncMode
{
    /// <summary>不自动搬运（仅用于映射收纳盒）</summary>
    None,

    /// <summary>复制文件到目标目录</summary>
    Copy,

    /// <summary>移动文件到目标目录</summary>
    Move
}

/// <summary>卡片内项的类型</summary>
public enum ItemType
{
    /// <summary>软件/程序快捷方式</summary>
    Shortcut,

    /// <summary>文件引用</summary>
    File,

    /// <summary>文件夹引用</summary>
    Folder,

    /// <summary>网址链接</summary>
    Url,

    /// <summary>分隔线</summary>
    Separator
}
