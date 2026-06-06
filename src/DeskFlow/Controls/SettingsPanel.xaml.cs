using DeskFlow.Features.Cards.Models;
using DeskFlow.Features.Common;
using DeskFlow.Features.Settings;
using Microsoft.Win32;
using System.Windows.Controls.Primitives;

namespace DeskFlow.Controls;

/// <summary>设置面板 — 主控制界面（所有事件在代码中注册，避免 XAML 初始化空引用）</summary>
public partial class SettingsPanel : Window
{
    private readonly ConfigService _configService;
    private DeskFlowConfig _config;
    private readonly Action<DeskFlowConfig> _onApply;

    // 卡片视图模型
    private sealed record CardViewModel(string CardId, string CardName, string DisplayIcon, string TypeLabel, string SizeLabel, bool IsVisible = true);
    private sealed record DockViewModel(string ItemName, string ItemPath, int ItemIndex);

    public SettingsPanel(ConfigService configService, DeskFlowConfig config, Action<DeskFlowConfig> onApply)
    {
        InitializeComponent(); // 先初始化，x:Name 字段在此之后才可用

        _configService = configService;
        _config = config;
        _onApply = onApply;

        // ===== 所有事件在 InitializeComponent 之后手动注册 =====
        // 标题栏
        MinBtn.Click += (_, _) => Hide();
        CloseBtn.Click += (_, _) => { ApplySettings(); Close(); };

        // 导航
        NavCards.Checked += (_, _) => ShowNavPage(PageCards);
        NavDock.Checked += (_, _) => ShowNavPage(PageDock);
        NavAppearance.Checked += (_, _) => ShowNavPage(PageAppearance);
        NavAbout.Checked += (_, _) => ShowNavPage(PageAbout);

        // 卡片管理
        AddMappingBtn.Click += (_, _) => AddCard("mapping");
        AddTargetBtn.Click += (_, _) => AddCard("target");
        AddTempBtn.Click += (_, _) => AddCard("temp");

        // 侧边栏位置
        PosLeft.Checked += (_, _) => _config.DockBar.Position = "left";
        PosRight.Checked += (_, _) => _config.DockBar.Position = "right";
        PosTop.Checked += (_, _) => _config.DockBar.Position = "top";
        PosBottom.Checked += (_, _) => _config.DockBar.Position = "bottom";
        AutoHideCheck.Checked += (_, _) => _config.DockBar.AutoHide = true;
        AutoHideCheck.Unchecked += (_, _) => _config.DockBar.AutoHide = false;
        WidthNarrow.Checked += (_, _) => _config.DockBar.Width = 48;
        WidthWide.Checked += (_, _) => _config.DockBar.Width = 64;
        AddDockItemBtn.Click += (_, _) => OnAddDockItem();

        // 外观
        ThemeBlack.Checked += (_, _) => _config.Settings.Theme = "black";
        ThemeWhite.Checked += (_, _) => _config.Settings.Theme = "white";
        ThemeTransparent.Checked += (_, _) => _config.Settings.Theme = "transparent";
        ThemeAcrylic.Checked += (_, _) => _config.Settings.Theme = "acrylic";
        ThemeMica.Checked += (_, _) => _config.Settings.Theme = "mica";
        ThemeLiquidGlass.Checked += (_, _) => _config.Settings.Theme = "liquid-glass";

        // 颜色选择按钮（x:Name 不方便，用 Tag 遍历）
        foreach (var child in GetColorButtons())
        {
            if (child is Button btn && btn.Tag is string color)
                btn.Click += (_, _) => _config.Settings.AccentColor = color;
        }

        // 关于
        ExportBtn.Click += (_, _) => OnExportConfig();

        // 保存
        SaveBtn.Click += (_, _) => { ApplySettings(); };

        // ===== XAML 初始化完成后加载数据 =====
        Loaded += (_, _) =>
        {
            ReloadAll();
            ThemeManager.ApplyTheme(this, _config.Settings.ThemeEnum);
        };
    }

    #region 导航

    private void ShowNavPage(ScrollViewer active)
    {
        PageCards.Visibility = active == PageCards ? Visibility.Visible : Visibility.Collapsed;
        PageDock.Visibility = active == PageDock ? Visibility.Visible : Visibility.Collapsed;
        PageAppearance.Visibility = active == PageAppearance ? Visibility.Visible : Visibility.Collapsed;
        PageAbout.Visibility = active == PageAbout ? Visibility.Visible : Visibility.Collapsed;
    }

    #endregion

    #region 数据加载

    private void ReloadAll()
    {
        RefreshCardList();
        LoadDockSettings();
        LoadAppearance();
    }

    private void RefreshCardList()
    {
        var vms = _config.Cards.Select(c =>
        {
            var sizeLabel = c.SizePreset switch
            {
                "small" => "小",
                "large" => "大",
                _ => "中"
            };
            return new CardViewModel(
                c.Id,
                c.Name,
                c.IsTemp ? "📋" : c.IsTarget ? "📂" : "📦",
                c.IsTemp ? "临时文件卡" : c.IsTarget ? "目标收纳盒" : "映射收纳盒",
                sizeLabel,
                true
            );
        }).ToList();
        CardList.ItemsSource = vms;

        // 只绑定一次事件，避免泄漏
        CardList.ItemContainerGenerator.StatusChanged -= OnCardListGenerated;
        CardList.ItemContainerGenerator.StatusChanged += OnCardListGenerated;

        UpdateStatusBar();
    }

    /// <summary>卡片列表渲染完成后，为每个按钮注册事件</summary>
    private void OnCardListGenerated(object? sender, EventArgs e)
    {
        if (CardList.ItemContainerGenerator.Status != GeneratorStatus.ContainersGenerated) return;

        foreach (var item in CardList.Items)
        {
            var container = CardList.ItemContainerGenerator.ContainerFromItem(item) as ContentPresenter;
            if (container == null) continue;

            // 删除按钮
            var deleteBtn = FindVisualChild<Button>(container, "DeleteCardBtn");
            if (deleteBtn != null)
            {
                deleteBtn.Click -= OnDeleteCardClick;
                deleteBtn.Click += OnDeleteCardClick;
            }

            // 重命名按钮
            var renameBtn = FindVisualChild<Button>(container, "RenameCardBtn");
            if (renameBtn != null)
            {
                renameBtn.Click -= OnRenameCardClick;
                renameBtn.Click += OnRenameCardClick;
            }
        }
    }

    /// <summary>侧边栏项目列表渲染完成后，为移除按钮注册事件</summary>
    private void OnDockListGenerated(object? sender, EventArgs e)
    {
        if (DockItemList.ItemContainerGenerator.Status != GeneratorStatus.ContainersGenerated) return;

        foreach (var item in DockItemList.Items)
        {
            var container = DockItemList.ItemContainerGenerator.ContainerFromItem(item) as ContentPresenter;
            if (container == null) continue;
            var btn = FindVisualChild<Button>(container, "RemoveDockBtn");
            if (btn != null)
            {
                btn.Click -= OnRemoveDockClick;
                btn.Click += OnRemoveDockClick;
            }
        }
    }

    private void LoadDockSettings()
    {
        switch (_config.DockBar.Position)
        {
            case "left": PosLeft.IsChecked = true; break;
            case "right": PosRight.IsChecked = true; break;
            case "top": PosTop.IsChecked = true; break;
            case "bottom": PosBottom.IsChecked = true; break;
            default: PosLeft.IsChecked = true; break;
        }

        AutoHideCheck.IsChecked = _config.DockBar.AutoHide;

        WidthNarrow.IsChecked = _config.DockBar.Width <= 48;
        WidthWide.IsChecked = _config.DockBar.Width > 48;

        var vms = _config.DockBar.Items.Select((di, i) =>
            new DockViewModel(di.Name, di.TargetPath, i)
        ).ToList();
        DockItemList.ItemsSource = vms;

        // 为非移除按钮注册事件（只绑一次，避免泄漏）
        DockItemList.ItemContainerGenerator.StatusChanged -= OnDockListGenerated;
        DockItemList.ItemContainerGenerator.StatusChanged += OnDockListGenerated;
    }

    private void LoadAppearance()
    {
        // 根据主题名选中对应的 RadioButton
        var theme = _config.Settings.Theme;
        if (theme == "black") ThemeBlack.IsChecked = true;
        else if (theme == "white") ThemeWhite.IsChecked = true;
        else if (theme == "transparent") ThemeTransparent.IsChecked = true;
        else if (theme == "acrylic") ThemeAcrylic.IsChecked = true;
        else if (theme == "mica") ThemeMica.IsChecked = true;
        else ThemeLiquidGlass.IsChecked = true; // 默认
    }

    #endregion

    #region 卡片操作

    private void AddCard(string cardType)
    {
        if (cardType == "target")
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择目标收纳盒绑定的文件夹"
            };
            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

            var card = new CardModel
            {
                Name = $"📂 {Path.GetFileName(dialog.SelectedPath)}",
                CardType = "target",
                BindPath = dialog.SelectedPath,
                SyncMode = "copy",
                Position = new Position { X = 100 + _config.Cards.Count * 30, Y = 100 + _config.Cards.Count * 30 }
            };
            _config.Cards.Add(card);
        }
        else
        {
            var card = new CardModel
            {
                Name = cardType == "temp" ? "新建临时文件卡" : "新建映射收纳盒",
                CardType = cardType, // 确保 temp 类型正确传递
                SyncMode = "none",
                Position = new Position { X = 100 + _config.Cards.Count * 30, Y = 100 + _config.Cards.Count * 30 }
            };
            _config.Cards.Add(card);
        }

        EnsureWorkspace();
        RefreshCardList();
    }

    private void OnDeleteCardClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string cardId)
        {
            var card = _config.Cards.FirstOrDefault(c => c.Id == cardId);
            if (card == null) return;

            if (MessageBox.Show($"确定删除「{card.Name}」？\n卡片内的快捷方式不受影响。", "删除卡片",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            _config.Cards.Remove(card);
            foreach (var ws in _config.Workspaces)
                ws.Cards.Remove(cardId);

            RefreshCardList();
        }
    }

    /// <summary>修改卡片名称</summary>
    private void OnRenameCardClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string cardId)
        {
            var card = _config.Cards.FirstOrDefault(c => c.Id == cardId);
            if (card == null) return;

            var input = new TextInputDialog("重命名卡片", "新名称:", card.Name);
            if (input.ShowDialog() == true)
            {
                card.Name = input.InputText;
                RefreshCardList();
            }
        }
    }

    private void OnRemoveDockClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is int index && index >= 0 && index < _config.DockBar.Items.Count)
        {
            _config.DockBar.Items.RemoveAt(index);
            LoadDockSettings();
        }
    }

    private void OnAddDockItem()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择要添加到侧边栏的程序",
            Filter = "可执行文件 (*.exe)|*.exe|快捷方式 (*.lnk)|*.lnk|所有文件 (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            _config.DockBar.Items.Add(new DockItem
            {
                Name = Path.GetFileNameWithoutExtension(dialog.FileName),
                TargetPath = dialog.FileName
            });
            LoadDockSettings();
        }
    }

    private void EnsureWorkspace()
    {
        if (_config.Workspaces.Count == 0)
        {
            _config.Workspaces.Add(new Workspace { Id = "ws_main", Name = "主工作区" });
        }
        var lastCard = _config.Cards[^1];
        if (!_config.Workspaces[0].Cards.Contains(lastCard.Id))
            _config.Workspaces[0].Cards.Add(lastCard.Id);
    }

    #endregion

    #region 保存与导出

    private void ApplySettings()
    {
        // 保存配置
        _configService.Save(_config);

        // 应用主题 + 强调色到所有窗口
        ThemeManager.ApplyToAllWindows(_config.Settings.ThemeEnum, _config.Settings.AccentColor);

        // 通知 MainWindow 更新所有窗口
        _onApply?.Invoke(_config);
        StatusText.Text = "✅ 设置已保存";
    }

    private void OnExportConfig()
    {
        var dialog = new SaveFileDialog
        {
            Title = "导出配置文件",
            FileName = $"DeskFlow_config_{DateTime.Now:yyyyMMdd}.json",
            Filter = "JSON 文件 (*.json)|*.json"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var src = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DeskFlow", "config.json"
                );
                File.Copy(src, dialog.FileName, overwrite: true);
                StatusText.Text = $"✅ 已导出到: {dialog.FileName}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    #endregion

    #region 辅助

    private void UpdateStatusBar()
    {
        var mapping = _config.Cards.Count(c => c.CardType == "mapping");
        var target = _config.Cards.Count(c => c.CardType == "target");
        var temp = _config.Cards.Count(c => c.CardType == "temp");
        StatusText.Text = $"共 {_config.Cards.Count} 张卡片（映射 {mapping} / 目标 {target} / 临时 {temp}）";
    }

    private IEnumerable<Button> GetColorButtons()
    {
        // 遍历外观页的颜色按钮（父容器是 StackPanel，外观页是 PageAppearance）
        var stack = FindVisualChild<StackPanel>(PageAppearance);
        if (stack == null) yield break;
        foreach (var child in stack.Children)
            if (child is Button btn && btn.Tag is string s && s.StartsWith("#"))
                yield return btn;
    }

    private static T? FindVisualChild<T>(DependencyObject parent, string? childName = null) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t && (childName == null || (child is FrameworkElement fe && fe.Name == childName)))
                return t;

            var found = FindVisualChild<T>(child, childName);
            if (found != null) return found;
        }
        return null;
    }

    #endregion

    #region 窗口拖拽

    /// <summary>标题栏拖拽移动窗口</summary>
    private void OnTitleBarDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    #endregion
}
