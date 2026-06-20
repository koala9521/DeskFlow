using DeskFlow.Features.Cards.Models;
using DeskFlow.Features.Common;
using DeskFlow.Features.Settings;
using Microsoft.Win32;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskFlow.Controls;

/// <summary>
/// 设置面板主窗口。
/// 这里统一负责：
/// 1. 把配置模型映射成界面可显示的数据。
/// 2. 处理用户在设置界面的即时操作。
/// 3. 在需要时把修改立即保存并回推到主程序。
/// </summary>
public partial class SettingsPanel : Window
{
    private readonly ConfigService _configService;
    private DeskFlowConfig _config;
    private readonly Action<DeskFlowConfig> _onApply;

    /// <summary>
    /// 卡片管理页使用的轻量视图模型。
    /// 只保留界面显示所需字段，避免直接把完整 CardModel 暴露给模板。
    /// </summary>
    private sealed class CardViewModel
    {
        public required string CardId { get; init; }
        public required string CardName { get; init; }
        public required string DisplayIcon { get; init; }
        public required string Subtitle { get; init; }
        public required string SizeLabel { get; init; }
        public bool IsVisible { get; init; }
    }

    /// <summary>
    /// 侧边栏项目列表使用的轻量视图模型。
    /// </summary>
    private sealed class DockViewModel
    {
        public required string ItemName { get; init; }
        public required string ItemPath { get; init; }
        public required int ItemIndex { get; init; }
        public required string HotkeyDisplay { get; init; }
    }

    public SettingsPanel(ConfigService configService, DeskFlowConfig config, Action<DeskFlowConfig> onApply)
    {
        InitializeComponent();

        _configService = configService;
        _config = config;
        _onApply = onApply;

        BindStaticEvents();

        Loaded += (_, _) =>
        {
            ReloadAll();
            ThemeManager.ApplyToAllWindows(_config.Settings.ThemeEnum, _config.Settings.AccentColor);
        };
    }

    /// <summary>
    /// 统一绑定静态控件事件。
    /// 这样构造函数保持清晰，后续也更容易排查某个按钮或开关的行为。
    /// </summary>
    private void BindStaticEvents()
    {
        MinBtn.Click += (_, _) => Hide();
        CloseBtn.Click += (_, _) => { ApplySettings(); Close(); };
        SaveBtn.Click += (_, _) => ApplySettings();
        ExportBtn.Click += (_, _) => OnExportConfig();

        NavCards.Checked += (_, _) => ShowNavPage(PageCards);
        NavDock.Checked += (_, _) => ShowNavPage(PageDock);
        NavAppearance.Checked += (_, _) => ShowNavPage(PageAppearance);
        NavAbout.Checked += (_, _) => ShowNavPage(PageAbout);

        AddMappingBtn.Click += (_, _) => AddCard("mapping");
        AddTargetBtn.Click += (_, _) => AddCard("target");
        AddTempBtn.Click += (_, _) => AddCard("temp");

        PosLeft.Checked += (_, _) => SetDockPosition("left");
        PosRight.Checked += (_, _) => SetDockPosition("right");
        PosTop.Checked += (_, _) => SetDockPosition("top");
        PosBottom.Checked += (_, _) => SetDockPosition("bottom");
        AutoHideCheck.Checked += (_, _) => SetDockAutoHide(true);
        AutoHideCheck.Unchecked += (_, _) => SetDockAutoHide(false);
        WidthNarrow.Checked += (_, _) => SetDockWidth(48);
        WidthWide.Checked += (_, _) => SetDockWidth(64);
        AddDockItemBtn.Click += (_, _) => OnAddDockItem();

        EditOpenPanelHotkeyBtn.Click += (_, _) => EditGlobalHotkey(
            "Open control panel",
            () => _config.Settings.OpenPanelHotkey,
            value => _config.Settings.OpenPanelHotkey = value);
        ClearOpenPanelHotkeyBtn.Click += (_, _) => ClearGlobalHotkey(
            () => _config.Settings.OpenPanelHotkey = null);
        EditToggleCardsHotkeyBtn.Click += (_, _) => EditGlobalHotkey(
            "Toggle all cards",
            () => _config.Settings.ToggleCardsHotkey,
            value => _config.Settings.ToggleCardsHotkey = value);
        ClearToggleCardsHotkeyBtn.Click += (_, _) => ClearGlobalHotkey(
            () => _config.Settings.ToggleCardsHotkey = null);

        ThemeBlack.Checked += (_, _) => PreviewTheme("black");
        ThemeWhite.Checked += (_, _) => PreviewTheme("white");
        ThemeTransparent.Checked += (_, _) => PreviewTheme("transparent");
        ThemeAcrylic.Checked += (_, _) => PreviewTheme("acrylic");
        ThemeMica.Checked += (_, _) => PreviewTheme("mica");
        ThemeLiquidGlass.Checked += (_, _) => PreviewTheme("liquid-glass");

        foreach (var colorButton in GetColorButtons())
        {
            if (colorButton.Tag is string color)
                colorButton.Click += (_, _) => PreviewAccent(color);
        }

        CardList.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnCardListButtonClick));
        CardList.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(OnCardVisibilityChanged));
        CardList.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(OnCardVisibilityChanged));
        DockItemList.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnDockListButtonClick));
    }

    /// <summary>
    /// 切换左侧导航对应的页面。
    /// </summary>
    private void ShowNavPage(ScrollViewer active)
    {
        PageCards.Visibility = active == PageCards ? Visibility.Visible : Visibility.Collapsed;
        PageDock.Visibility = active == PageDock ? Visibility.Visible : Visibility.Collapsed;
        PageAppearance.Visibility = active == PageAppearance ? Visibility.Visible : Visibility.Collapsed;
        PageAbout.Visibility = active == PageAbout ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// 一次性刷新设置面板全部数据。
    /// 在窗口初次打开时调用，确保界面状态与配置一致。
    /// </summary>
    private void ReloadAll()
    {
        RefreshCardList();
        LoadDockSettings();
        LoadAppearance();
    }

    /// <summary>
    /// 重新生成卡片列表的界面数据。
    /// 这里故意做一次投影，便于把底层模型转换成更适合显示的文本和标记。
    /// </summary>
    private void RefreshCardList()
    {
        CardList.ItemsSource = _config.Cards.Select(card => new CardViewModel
        {
            CardId = card.Id,
            CardName = card.Name,
            DisplayIcon = card.CardType switch
            {
                "target" => "T",
                "temp" => "P",
                _ => "M"
            },
            Subtitle = $"{card.CardType} | {(card.IsHidden ? "hidden" : "visible")}",
            SizeLabel = card.SizePreset switch
            {
                "small" => "S",
                "large" => "L",
                _ => "M"
            },
            IsVisible = !card.IsHidden
        }).ToList();

        UpdateStatusBar();
    }

    /// <summary>
    /// 把当前侧边栏配置回填到设置界面。
    /// </summary>
    private void LoadDockSettings()
    {
        PosLeft.IsChecked = _config.DockBar.Position == "left";
        PosRight.IsChecked = _config.DockBar.Position == "right";
        PosTop.IsChecked = _config.DockBar.Position == "top";
        PosBottom.IsChecked = _config.DockBar.Position == "bottom";

        AutoHideCheck.IsChecked = _config.DockBar.AutoHide;
        WidthNarrow.IsChecked = _config.DockBar.Width <= 48;
        WidthWide.IsChecked = _config.DockBar.Width > 48;

        DockItemList.ItemsSource = _config.DockBar.Items.Select((item, index) => new DockViewModel
        {
            ItemName = item.Name,
            ItemPath = item.TargetPath,
            ItemIndex = index,
            HotkeyDisplay = string.IsNullOrWhiteSpace(item.Hotkey) ? "No hotkey" : item.Hotkey
        }).ToList();

        OpenPanelHotkeyText.Text = string.IsNullOrWhiteSpace(_config.Settings.OpenPanelHotkey)
            ? "Not set"
            : _config.Settings.OpenPanelHotkey;
        ToggleCardsHotkeyText.Text = string.IsNullOrWhiteSpace(_config.Settings.ToggleCardsHotkey)
            ? "Not set"
            : _config.Settings.ToggleCardsHotkey;
    }

    /// <summary>
    /// 把外观配置回填到主题选项。
    /// </summary>
    private void LoadAppearance()
    {
        ThemeBlack.IsChecked = _config.Settings.Theme == "black";
        ThemeWhite.IsChecked = _config.Settings.Theme == "white";
        ThemeTransparent.IsChecked = _config.Settings.Theme == "transparent";
        ThemeAcrylic.IsChecked = _config.Settings.Theme == "acrylic";
        ThemeMica.IsChecked = _config.Settings.Theme == "mica";
        ThemeLiquidGlass.IsChecked = _config.Settings.Theme == "liquid-glass";
    }

    private void SetDockPosition(string position)
    {
        _config.DockBar.Position = position;
        ApplyLiveChanges("Updated dock position.");
    }

    private void SetDockAutoHide(bool enabled)
    {
        _config.DockBar.AutoHide = enabled;
        ApplyLiveChanges("Updated auto-hide.");
    }

    private void SetDockWidth(double width)
    {
        _config.DockBar.Width = width;
        ApplyLiveChanges("Updated dock width.");
    }

    /// <summary>
    /// 主题预览不会等用户点击“保存”才生效。
    /// 这样用户能立刻看到切换结果，再决定是否保留。
    /// </summary>
    private void PreviewTheme(string theme)
    {
        _config.Settings.Theme = theme;
        ThemeManager.ApplyToAllWindows(_config.Settings.ThemeEnum, _config.Settings.AccentColor);
        StatusText.Text = "Theme preview updated.";
    }

    /// <summary>
    /// 强调色预览与主题预览相同，都是即时反馈。
    /// </summary>
    private void PreviewAccent(string color)
    {
        _config.Settings.AccentColor = color;
        ThemeManager.ApplyToAllWindows(_config.Settings.ThemeEnum, _config.Settings.AccentColor);
        StatusText.Text = "Accent preview updated.";
    }

    /// <summary>
    /// 从设置面板直接新增卡片。
    /// target 卡需要先选择绑定目录；其余卡片按默认模板创建。
    /// </summary>
    private void AddCard(string cardType)
    {
        if (cardType == "target")
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Choose target folder"
            };

            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                return;

            _config.Cards.Add(new CardModel
            {
                Name = $"Target {Path.GetFileName(dialog.SelectedPath)}",
                CardType = "target",
                BindPath = dialog.SelectedPath,
                SyncMode = "copy",
                Position = new Position { X = 100 + _config.Cards.Count * 30, Y = 100 + _config.Cards.Count * 30 }
            });
        }
        else
        {
            _config.Cards.Add(new CardModel
            {
                Name = cardType == "temp" ? "Temp Card" : "Mapping Card",
                CardType = cardType,
                SyncMode = "none",
                Position = new Position { X = 100 + _config.Cards.Count * 30, Y = 100 + _config.Cards.Count * 30 }
            });
        }

        EnsureWorkspace();
        RefreshCardList();
        ApplyLiveChanges("Added card.");
    }

    /// <summary>
    /// 卡片列表内部按钮统一走事件代理。
    /// 这样不需要在模板生成后逐个找按钮再绑定事件，结构更稳。
    /// </summary>
    private void OnCardListButtonClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
            return;

        var button = FindAncestor<Button>(source);
        if (button?.Tag is not string cardId)
            return;

        var card = _config.Cards.FirstOrDefault(item => item.Id == cardId);
        if (card == null)
            return;

        if (button.Name == "DeleteCardBtn")
        {
            if (MessageBox.Show(
                    $"Delete card \"{card.Name}\"?",
                    "Delete card",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            _config.Cards.Remove(card);
            foreach (var workspace in _config.Workspaces)
                workspace.Cards.Remove(cardId);

            RefreshCardList();
            ApplyLiveChanges("Deleted card.");
            return;
        }

        if (button.Name == "RenameCardBtn")
        {
            var input = new TextInputDialog("Rename card", "Name:", card.Name);
            if (input.ShowDialog() == true)
            {
                card.Name = input.InputText;
                RefreshCardList();
                ApplyLiveChanges("Renamed card.");
            }
        }
    }

    /// <summary>
    /// 卡片显隐开关的统一入口。
    /// </summary>
    private void OnCardVisibilityChanged(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
            return;

        var toggle = FindAncestor<ToggleButton>(source);
        if (toggle?.Name != "CardVisibleToggle" || toggle.Tag is not string cardId)
            return;

        var card = _config.Cards.FirstOrDefault(item => item.Id == cardId);
        if (card == null)
            return;

        card.IsHidden = toggle.IsChecked != true;
        RefreshCardList();
        ApplyLiveChanges("Updated card visibility.");
    }

    /// <summary>
    /// 侧边栏列表内部按钮统一走事件代理。
    /// </summary>
    private void OnDockListButtonClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
            return;

        var button = FindAncestor<Button>(source);
        if (button?.Tag is not int index || index < 0 || index >= _config.DockBar.Items.Count)
            return;

        if (button.Name == "RemoveDockBtn")
        {
            _config.DockBar.Items.RemoveAt(index);
            LoadDockSettings();
            ApplyLiveChanges("Removed dock shortcut.");
            return;
        }

        if (button.Name == "EditDockHotkeyBtn")
        {
            var item = _config.DockBar.Items[index];
            if (TryPromptHotkey($"Hotkey for {item.Name}", item.Hotkey, out var normalized))
            {
                item.Hotkey = normalized;
                LoadDockSettings();
                ApplyLiveChanges($"Updated hotkey for {item.Name}.");
            }

            return;
        }

        if (button.Name == "RemoveDockHotkeyBtn")
        {
            _config.DockBar.Items[index].Hotkey = null;
            LoadDockSettings();
            ApplyLiveChanges("Cleared dock item hotkey.");
        }
    }

    private void OnAddDockItem()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose app or shortcut",
            Filter = "Programs and shortcuts (*.exe;*.lnk)|*.exe;*.lnk|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true)
            return;

        _config.DockBar.Items.Add(new DockItem
        {
            Name = Path.GetFileNameWithoutExtension(dialog.FileName),
            TargetPath = dialog.FileName,
            Hotkey = null
        });

        LoadDockSettings();
        ApplyLiveChanges("Added dock shortcut.");
    }

    /// <summary>
    /// 新增卡片后确保至少有一个工作区，并把新卡片挂进去。
    /// </summary>
    private void EnsureWorkspace()
    {
        if (_config.Workspaces.Count == 0)
        {
            _config.Workspaces.Add(new Workspace
            {
                Id = "ws_main",
                Name = "Main workspace"
            });
        }

        var cardId = _config.Cards[^1].Id;
        if (!_config.Workspaces[0].Cards.Contains(cardId))
            _config.Workspaces[0].Cards.Add(cardId);
    }

    /// <summary>
    /// 即时生效型操作统一走这里：
    /// - 应用主题/强调色
    /// - 保存配置
    /// - 通知主窗口刷新运行态
    /// - 更新状态栏文案
    /// </summary>
    private void ApplyLiveChanges(string statusMessage)
    {
        ThemeManager.ApplyToAllWindows(_config.Settings.ThemeEnum, _config.Settings.AccentColor);
        _configService.Save(_config);
        _onApply(_config);
        StatusText.Text = statusMessage;
    }

    /// <summary>
    /// 点击“保存设置”时的显式保存入口。
    /// 和即时生效不同，这里更像一次人工确认。
    /// </summary>
    private void ApplySettings()
    {
        _configService.Save(_config);
        ThemeManager.ApplyToAllWindows(_config.Settings.ThemeEnum, _config.Settings.AccentColor);
        _onApply(_config);
        StatusText.Text = "Settings saved.";
    }

    private void OnExportConfig()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export config",
            FileName = $"DeskFlow_config_{DateTime.Now:yyyyMMdd}.json",
            Filter = "JSON (*.json)|*.json"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            var source = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DeskFlow",
                "config.json");
            File.Copy(source, dialog.FileName, overwrite: true);
            StatusText.Text = $"Exported to {dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Export failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 状态栏主要用于给用户一个当前配置规模的快速摘要。
    /// </summary>
    private void UpdateStatusBar()
    {
        var mapping = _config.Cards.Count(card => card.CardType == "mapping");
        var target = _config.Cards.Count(card => card.CardType == "target");
        var temp = _config.Cards.Count(card => card.CardType == "temp");
        StatusText.Text = $"Cards: {_config.Cards.Count} | mapping {mapping} | target {target} | temp {temp}";
    }

    private void EditGlobalHotkey(string label, Func<string?> getter, Action<string?> setter)
    {
        if (!TryPromptHotkey(label, getter(), out var normalized))
            return;

        setter(normalized);
        LoadDockSettings();
        ApplyLiveChanges($"Updated hotkey: {label}.");
    }

    private void ClearGlobalHotkey(Action clearAction)
    {
        clearAction();
        LoadDockSettings();
        ApplyLiveChanges("Cleared global hotkey.");
    }

    /// <summary>
    /// 弹出快捷键输入框，并在保存前做格式归一化。
    /// 统一入口能保证全局热键和单项热键使用同一套规则。
    /// </summary>
    private static bool TryPromptHotkey(string title, string? currentValue, out string? normalized)
    {
        var input = new TextInputDialog(title, "Hotkey:", currentValue ?? string.Empty);
        if (input.ShowDialog() != true)
        {
            normalized = null;
            return false;
        }

        if (string.IsNullOrWhiteSpace(input.InputText))
        {
            normalized = null;
            return true;
        }

        if (HotkeyService.TryNormalizeHotkey(input.InputText, out normalized, out var error))
            return true;

        MessageBox.Show(
            $"{error}\n\nExamples: Ctrl+Alt+1, Ctrl+Shift+P, Win+F8",
            "Hotkey format",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        return false;
    }

    /// <summary>
    /// 从外观页里找出颜色按钮。
    /// 颜色按钮本身没有逐个命名，因此按 Tag 约定收集。
    /// </summary>
    private IEnumerable<Button> GetColorButtons()
    {
        var stackPanel = FindVisualChild<StackPanel>(PageAppearance);
        if (stackPanel == null)
            yield break;

        foreach (var child in stackPanel.Children)
        {
            if (child is Button button && button.Tag is string value && value.StartsWith('#'))
                yield return button;
        }
    }

    /// <summary>
    /// 递归向下查找可视树中的某类子控件。
    /// </summary>
    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T typedChild)
                return typedChild;

            var nested = FindVisualChild<T>(child);
            if (nested != null)
                return nested;
        }

        return null;
    }

    /// <summary>
    /// 从事件源一路向上查找指定类型的祖先控件。
    /// 事件代理模式里会频繁用到这个辅助方法。
    /// </summary>
    private static T? FindAncestor<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child != null)
        {
            if (child is T typed)
                return typed;

            child = VisualTreeHelper.GetParent(child);
        }

        return null;
    }

    private void OnTitleBarDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }
}
