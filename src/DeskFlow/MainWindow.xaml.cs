using System.Windows;
using System.Windows.Threading;
using DeskFlow.Controls;
using DeskFlow.Models;
using DeskFlow.Services;

namespace DeskFlow;

/// <summary>
/// 主窗口（托盘后台）— 管理所有卡片、侧边栏、配置
/// </summary>
public partial class MainWindow : Window
{
    private readonly ConfigService _configService;
    private readonly FileSyncService _syncService;
    private DeskFlowConfig _config = new();

    private DockBar? _dockBar;
    private readonly List<FloatingCard> _cards = new();
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private System.Windows.Forms.ContextMenuStrip? _trayMenu;

    private readonly DispatcherTimer _autoSaveTimer;

    public MainWindow()
    {
        InitializeComponent();

        _configService = new ConfigService();
        _syncService = new FileSyncService(_configService);

        // 自动保存定时器：每 30 秒保存一次配置
        _autoSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _autoSaveTimer.Tick += (s, e) => SaveConfig();
        _autoSaveTimer.Start();

        // 窗口无需显示，直接在构造中初始化（Loaded 在没有 Show() 时不会触发）
        Closing += OnClosing;
        InitApp();
    }

    private void InitApp()
    {
        try
        {
            // 加载配置
            _config = _configService.Load();
            DebugLog("配置加载完成");

            // 初始化系统托盘
            InitTrayIcon();
            DebugLog("托盘图标初始化完成");

            // 初始化侧边栏
            InitDockBar();
            DebugLog("侧边栏初始化完成");

            // 初始化所有卡片
            InitCards();
            DebugLog($"卡片初始化完成 ({_cards.Count} 张)");

            // 注册进程退出时的保存
            AppDomain.CurrentDomain.ProcessExit += (s, e) => SaveConfig();
        }
        catch (Exception ex)
        {
            DebugLog($"初始化失败: {ex.Message}");
            DebugLog($"堆栈: {ex.StackTrace}");
            if (ex.InnerException != null)
            {
                DebugLog($"内部异常: {ex.InnerException.Message}");
            }
        }
    }

    private static void DebugLog(string msg)
    {
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeskFlow", "debug.log"
        );
        try
        {
            File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] {msg}\n");
        }
        catch { }
        System.Diagnostics.Debug.WriteLine($"[DeskFlow] {msg}");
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

        // ===== 主控制面板 =====
        var openPanel = new System.Windows.Forms.ToolStripMenuItem("📋 打开控制面板", null, (s, e) => OpenSettingsPanel());
        openPanel.Font = new System.Drawing.Font(openPanel.Font, System.Drawing.FontStyle.Bold);
        _trayMenu.Items.Add(openPanel);
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        // ===== 卡片管理菜单 =====
        var newMappingCard = new System.Windows.Forms.ToolStripMenuItem("新建映射收纳盒", null, (s, e) => CreateCard("mapping"));
        var newTargetCard = new System.Windows.Forms.ToolStripMenuItem("新建目标收纳盒", null, (s, e) => CreateCard("target"));

        var newCardMenu = new System.Windows.Forms.ToolStripMenuItem("新建卡片");
        newCardMenu.DropDownItems.Add(newMappingCard);
        newCardMenu.DropDownItems.Add(newTargetCard);

        var showAllCards = new System.Windows.Forms.ToolStripMenuItem("显示所有卡片", null, (s, e) => ToggleAllCards());
        showAllCards.Checked = true;
        showAllCards.CheckOnClick = true;

        _trayMenu.Items.Add(newCardMenu);
        _trayMenu.Items.Add(showAllCards);
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        // ===== 侧边栏 =====
        var toggleDockBar = new System.Windows.Forms.ToolStripMenuItem("显示侧边栏", null, (s, e) => ToggleDockBar());
        toggleDockBar.Checked = true;
        toggleDockBar.CheckOnClick = true;
        _trayMenu.Items.Add(toggleDockBar);

        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        // ===== 其他 =====
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripMenuItem("整理桌面", null, (s, e) => OrganizeDesktop()));
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        var aboutItem = new System.Windows.Forms.ToolStripMenuItem("关于 DeskFlow");
        aboutItem.Click += (s, e) =>
        {
            MessageBox.Show(
                "DeskFlow v0.1\n\n个人桌面优化工具\n液态玻璃 · 浮动卡片 · 文件同步",
                "关于",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
        };
        _trayMenu.Items.Add(aboutItem);

        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripMenuItem("退出", null, (s, e) => ExitApp()));

        _trayIcon.ContextMenuStrip = _trayMenu;

        // 双击托盘图标 → 切换显示/隐藏所有卡片
        _trayIcon.DoubleClick += (s, e) => ToggleAllCards();
    }

    #endregion

    #region 侧边栏

    private void InitDockBar()
    {
        if (_dockBar != null) return;

        _dockBar = new DockBar();
        _dockBar.AutoHideEnabled = _config.DockBar.AutoHide;
        _dockBar.DockPosition = _config.DockBar.Position;
        _dockBar.LoadItems(_config.DockBar.Items);
        _dockBar.Show();
    }

    private void ToggleDockBar()
    {
        if (_dockBar == null) return;

        if (_dockBar.IsVisible)
            _dockBar.Hide();
        else
            _dockBar.Show();
    }

    #endregion

    #region 设置面板

    private SettingsPanel? _settingsPanel;

    private void OpenSettingsPanel()
    {
        if (_settingsPanel != null && _settingsPanel.IsVisible)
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

        // 应用侧边栏更改
        if (_dockBar != null)
        {
            _dockBar.DockPosition = _config.DockBar.Position;
            _dockBar.AutoHideEnabled = _config.DockBar.AutoHide;
            _dockBar.LoadItems(_config.DockBar.Items);
            _dockBar.RepositionWindow();

            // 如果侧边栏隐藏了，取消隐藏
            if (!_dockBar.IsVisible)
                _dockBar.Show();
        }

        // 重建卡片列表（增删卡片后需要重建）
        // 先把当前卡片窗口关闭
        foreach (var card in _cards.ToList())
        {
            card.CardClosed -= OnCardClosed;
            card.CardChanged -= OnCardChanged;
            card.Close();
        }
        _cards.Clear();

        // 重新创建卡片
        foreach (var cardModel in _config.Cards)
        {
            var card = new FloatingCard(cardModel, _configService, _syncService);
            card.CardClosed += OnCardClosed;
            card.CardChanged += OnCardChanged;
            card.Show();
            _cards.Add(card);
        }

        // 保存
        _configService.Save(_config);
    }

    #endregion

    #region 卡片管理

    private void InitCards()
    {
        // 关闭所有现有卡片
        foreach (var card in _cards.ToList())
        {
            card.Close();
        }
        _cards.Clear();

        // 从配置加载所有卡片
        foreach (var cardModel in _config.Cards)
        {
            CreateCardFromModel(cardModel);
        }
    }

    /// <summary>从模型创建卡片窗口</summary>
    private FloatingCard CreateCardFromModel(CardModel model)
    {
        var card = new FloatingCard(model, _configService, _syncService);

        card.CardClosed += OnCardClosed;
        card.CardChanged += OnCardChanged;
        card.Show();

        _cards.Add(card);
        return card;
    }

    /// <summary>交互式创建新卡片</summary>
    private void CreateCard(string cardType)
    {
        var card = new CardModel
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

        _config.Cards.Add(card);
        CreateCardFromModel(card);
        SaveConfig();
    }

    /// <summary>卡片被关闭</summary>
    private void OnCardClosed(FloatingCard card)
    {
        _cards.Remove(card);
        _config.Cards.Remove(card.Model);
        SaveConfig();
    }

    /// <summary>卡片内容被修改</summary>
    private void OnCardChanged(FloatingCard card)
    {
        // 触发的自动保存（定时器会处理）
    }

    /// <summary>切换所有卡片的显示状态</summary>
    private void ToggleAllCards()
    {
        var anyVisible = _cards.Any(c => c.IsVisible);
        foreach (var card in _cards)
        {
            if (anyVisible)
                card.Hide();
            else
                card.Show();
        }
    }

    #endregion

    #region 配置持久化

    private void SaveConfig()
    {
        // 同步侧边栏配置
        if (_dockBar != null)
        {
            _config.DockBar.Position = _dockBar.DockPosition;
            _config.DockBar.AutoHide = _dockBar.AutoHideEnabled;
        }

        _configService.Save(_config);
    }

    #endregion

    #region 辅助功能

    /// <summary>桌面一键整理：扫描桌面，将文件按类别归档</summary>
    private void OrganizeDesktop()
    {
        var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        var archiveDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "DeskFlow_Archive"
        );

        if (!Directory.Exists(archiveDir))
            Directory.CreateDirectory(archiveDir);

        var movedCount = 0;
        foreach (var file in Directory.GetFiles(desktopPath))
        {
            var ext = Path.GetExtension(file).ToLower();
            if (ext is ".lnk" or ".url")
                continue; // 不移动快捷方式

            // 按扩展名分类子目录
            var extDir = ext switch
            {
                ".doc" or ".docx" or ".pdf" or ".txt" or ".md" => "文档",
                ".jpg" or ".png" or ".gif" or ".bmp" or ".svg" => "图片",
                ".zip" or ".rar" or ".7z" => "压缩包",
                ".exe" or ".msi" => "安装包",
                _ => "其他"
            };

            var targetDir = Path.Combine(archiveDir, extDir);
            if (!Directory.Exists(targetDir))
                Directory.CreateDirectory(targetDir);

            try
            {
                var dest = Path.Combine(targetDir, Path.GetFileName(file));
                if (!File.Exists(dest))
                {
                    File.Move(file, dest);
                    movedCount++;
                }
            }
            catch { /* 跳过被占用的文件 */ }
        }

        MessageBox.Show(
            $"桌面整理完成！\n已归档 {movedCount} 个文件到\n{archiveDir}",
            "桌面整理",
            MessageBoxButton.OK,
            MessageBoxImage.Information
        );
    }

    #endregion

    #region 退出

    private void ExitApp()
    {
        SaveConfig();
        _syncService.Dispose();
        _trayIcon?.Dispose();
        Application.Current.Shutdown();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveConfig();
        _syncService.Dispose();
        _trayIcon?.Dispose();
    }

    #endregion
}
