using DeskFlow.Controls;
using DeskFlow.Features.Cards;
using DeskFlow.Features.Common;
using DeskFlow.Features.Desktop;
using DeskFlow.Features.Settings;
using DeskFlow.Features.Cards.Models;
using DeskFlow.Services;

namespace DeskFlow;

/// <summary>
/// 主窗口（托盘后台）— 协调各模块的启动和关闭。
/// 参考花笺：主窗口只做协调，不直接管理卡片。
/// </summary>
public partial class MainWindow : Window
{
    private readonly ConfigService _configService;
    private readonly FileSyncService _syncService;
    private readonly CardManager _cardManager;
    private readonly HotkeyService _hotkeyService;
    private DeskFlowConfig _config = new();

    private DockBar? _dockBar;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private System.Windows.Forms.ContextMenuStrip? _trayMenu;
    private readonly DispatcherTimer _autoSaveTimer;

    public MainWindow()
    {
        InitializeComponent();

        _configService = new ConfigService();
        _syncService = new FileSyncService(_configService);
        _cardManager = new CardManager(_configService, _syncService);
        _hotkeyService = new HotkeyService(new WindowInteropHelper(this).EnsureHandle());
        _cardManager.CardsChanged += () => { SaveConfig(); RefreshCardThumbnails(); };
        _cardManager.CardDeleted += RemoveCardFromConfig;

        // 自动保存：每 30 秒
        _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _autoSaveTimer.Tick += (_, _) => SaveConfig();
        _autoSaveTimer.Start();

        Closing += OnClosing;
        InitApp();
    }

    private void InitApp()
    {
        try
        {
            _config = _configService.Load();
            DebugLogger.Log("配置加载完成");

            InitTrayIcon();
            InitDockBar();
            _cardManager.LoadFromConfig(_config.Cards);
            RefreshCardThumbnails();
            ApplyHotkeys(showErrors: false);
            Dispatcher.BeginInvoke(OpenSettingsPanel, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            AppDomain.CurrentDomain.ProcessExit += (_, _) => SaveConfig();
        }
        catch (Exception ex)
        {
            DebugLogger.LogError("初始化失败", ex);
        }
    }

    #region 系统托盘

    private void InitTrayIcon()
    {
        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                System.Reflection.Assembly.GetExecutingAssembly().Location
            ),
            Text = "DeskFlow",
            Visible = true
        };

        _trayMenu = new System.Windows.Forms.ContextMenuStrip();

        // 主控制面板
        var openPanel = new System.Windows.Forms.ToolStripMenuItem("📋 打开控制面板", null, (_, _) => OpenSettingsPanel());
        _trayMenu.Items.Add(openPanel);
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        // 新建卡片
        var newCardMenu = new System.Windows.Forms.ToolStripMenuItem("新建卡片");
        newCardMenu.DropDownItems.Add(new System.Windows.Forms.ToolStripMenuItem("新建映射收纳盒", null, (_, _) => AddCard("mapping")));
        newCardMenu.DropDownItems.Add(new System.Windows.Forms.ToolStripMenuItem("新建目标收纳盒", null, (_, _) => AddCard("target")));
        newCardMenu.DropDownItems.Add(new System.Windows.Forms.ToolStripMenuItem("新建临时文件卡", null, (_, _) => AddCard("temp")));
        _trayMenu.Items.Add(newCardMenu);

        var showAllCards = new System.Windows.Forms.ToolStripMenuItem("显示所有卡片", null, (_, _) => _cardManager.ToggleVisibility())
        {
            CheckOnClick = true
        };
        _trayMenu.Items.Add(showAllCards);
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        // 侧边栏
        var toggleDockBar = new System.Windows.Forms.ToolStripMenuItem("显示侧边栏", null, (_, _) => ToggleDockBar())
        {
            CheckOnClick = true
        };
        _trayMenu.Items.Add(toggleDockBar);
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        // 桌面整理
        var organizeDesktop = new System.Windows.Forms.ToolStripMenuItem("整理桌面", null, (_, _) => OrganizeDesktop());
        _trayMenu.Items.Add(organizeDesktop);
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        // 关于 & 退出
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripMenuItem("关于 DeskFlow", null, (_, _) => ShowAbout()));
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripMenuItem("退出", null, (_, _) => ExitApp()));

        _trayIcon.ContextMenuStrip = _trayMenu;
        _trayIcon.DoubleClick += (_, _) => _cardManager.ToggleVisibility();
    }

    #endregion

    #region 侧边栏

    private void InitDockBar()
    {
        _dockBar ??= new DockBar();
        _dockBar.AutoHideEnabled = _config.DockBar.AutoHide;
        _dockBar.DockPosition = _config.DockBar.Position;
        _dockBar.DockWidth = _config.DockBar.Width;
        _dockBar.LoadItems(_config.DockBar.Items);
        _dockBar.ItemsChanged += OnDockBarItemsChanged;
        _dockBar.RequestOpenSettings += OpenSettingsPanel;
        _dockBar.CardThumbnailClicked += OnCardThumbnailClicked;
        _dockBar.CardThumbnailDragOut += OnCardThumbnailDragOut;
        _dockBar.Show();
    }

    private void OnCardThumbnailClicked(string cardId)
    {
        _cardManager.ToggleVisibility(cardId);
        RefreshCardThumbnails();
    }

    /// <summary>卡片缩略图从侧边栏拖出 → 显示/激活对应浮动卡片</summary>
    private void OnCardThumbnailDragOut(string cardId)
    {
        _cardManager.ToggleVisibility(cardId);
        RefreshCardThumbnails();
    }

    /// <summary>刷新侧边栏卡片缩略图</summary>
    private void RefreshCardThumbnails()
    {
        if (_dockBar == null) return;

        // 从 CardManager 收集卡片信息
        var cardThumbnails = _cardManager.GetCardThumbnailData();
        _dockBar.UpdateCardThumbnails(cardThumbnails);
    }

    private void OnDockBarItemsChanged()
    {
        // 侧边栏项目变更时持久化到配置
        if (_dockBar != null)
        {
            _config.DockBar.Items = _dockBar.GetItems();
            SaveConfig();
        }
    }

    private void ToggleDockBar()
    {
        if (_dockBar == null) return;
        if (_dockBar.IsVisible) _dockBar.Hide(); else _dockBar.Show();
    }

    #endregion

    #region 设置面板

    private SettingsPanel? _settingsPanel;

    private void OpenSettingsPanel()
    {
        if (_settingsPanel is { IsVisible: true })
        {
            _settingsPanel.Activate();
            return;
        }

        _settingsPanel = new SettingsPanel(_configService, _config, ApplySettingsFromPanel);
        _settingsPanel.Show();
    }

    private void ApplySettingsFromPanel(DeskFlowConfig newConfig)
    {
        _config = newConfig;

        // 更新侧边栏
        if (_dockBar != null)
        {
            _dockBar.DockPosition = _config.DockBar.Position;
            _dockBar.DockWidth = _config.DockBar.Width;
            _dockBar.AutoHideEnabled = _config.DockBar.AutoHide;
            _dockBar.LoadItems(_config.DockBar.Items);
            _dockBar.RepositionWindow();
            if (!_dockBar.IsVisible) _dockBar.Show();
        }

        // 重建卡片（配置变更后）
        _cardManager.RebuildAll(_config.Cards);
        _configService.Save(_config);
        ApplyHotkeys(showErrors: true);
    }

    #endregion

    #region 卡片操作

    private void AddCard(string cardType)
    {
        var card = _cardManager.CreateNew(cardType);
        _config.Cards.Add(card.Model);
        SaveConfig();
    }

    private void RemoveCardFromConfig(string cardId)
    {
        var card = _config.Cards.FirstOrDefault(c => c.Id == cardId);
        if (card != null)
            _config.Cards.Remove(card);

        foreach (var workspace in _config.Workspaces)
            workspace.Cards.Remove(cardId);

        SaveConfig();
        RefreshCardThumbnails();
    }

    #endregion

    #region 配置持久化

    private void SaveConfig()
    {
        if (_dockBar != null)
        {
            _config.DockBar.Position = _dockBar.DockPosition;
            _config.DockBar.AutoHide = _dockBar.AutoHideEnabled;
        }
        _configService.Save(_config);
    }

    private void ApplyHotkeys(bool showErrors)
    {
        var bindings = new List<(string label, string? hotkey, Action action)>
        {
            ("打开控制面板", _config.Settings.OpenPanelHotkey, OpenSettingsPanel),
            ("显示/隐藏全部卡片", _config.Settings.ToggleCardsHotkey, () => _cardManager.ToggleVisibility())
        };

        bindings.AddRange(_config.DockBar.Items.Select(item =>
            ($"侧边栏项目 {item.Name}", item.Hotkey, (Action)(() => LaunchTarget(item.TargetPath)))));

        var failures = _hotkeyService.ApplyBindings(bindings);
        if (showErrors && failures.Count > 0)
        {
            MessageBox.Show(
                "以下快捷键未能生效：\n\n" + string.Join("\n", failures),
                "快捷键注册",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static void LaunchTarget(string targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
            return;

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = targetPath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            DebugLogger.LogError($"快捷键启动失败: {targetPath}", ex);
        }
    }

    #endregion

    #region 辅助功能

    private void OrganizeDesktop()
    {
        var result = DesktopOrganizer.OrganizeDesktop();
        MessageBox.Show(
            $"桌面整理完成！\n已归档 {result.MovedCount} 个文件到\n{result.ArchivePath}",
            "桌面整理",
            MessageBoxButton.OK,
            MessageBoxImage.Information
        );
    }

    private static void ShowAbout()
    {
        MessageBox.Show(
            "DeskFlow v0.3.0\n\n个人桌面优化工具\n液态玻璃 · 浮动卡片 · 文件同步",
            "关于",
            MessageBoxButton.OK,
            MessageBoxImage.Information
        );
    }

    #endregion

    #region 退出

    private void ExitApp()
    {
        SaveConfig();
        _cardManager.Dispose();
        _syncService.Dispose();
        _hotkeyService.Dispose();
        _trayIcon?.Dispose();
        Application.Current.Shutdown();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        SaveConfig();
        _cardManager.Dispose();
        _syncService.Dispose();
        _hotkeyService.Dispose();
        _trayIcon?.Dispose();
    }

    #endregion
}
