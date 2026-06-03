using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using DeskFlow.Features.Cards.Models;
using DeskFlow.Features.Common;
using DeskFlow.Features.Settings;
using DeskFlow.Services;
using Microsoft.Win32;

namespace DeskFlow.Controls;

/// <summary>
/// 浮动卡片 — 映射收纳盒或目标收纳盒的 UI 容器
/// </summary>
public partial class FloatingCard : Window, INotifyPropertyChanged
{
    private readonly CardModel _model;
    private readonly FileSyncService _syncService;
    private readonly ConfigService _configService;
    private bool _isCollapsed;
    private bool _isDragging;
    private bool _isResizing;
    private Point _dragStart;
    private Point _resizeStart;
    private System.Windows.Size _resizeOriginalSize;
    private IntPtr _windowHandle;

    // 事件：通知外部卡片已被关闭
    public event Action<FloatingCard>? CardClosed;
    public event Action<FloatingCard>? CardChanged;

    #region 绑定属性

    public string CardName
    {
        get => _model.Name;
        set { _model.Name = value; OnPropertyChanged(); }
    }

    public string DisplayIcon => _model.IsTarget ? "📂" : "📦";

    public string CollapseIcon => _isCollapsed ? "□" : "─";

    public bool IsCollapsed
    {
        get => _isCollapsed;
        set { _isCollapsed = value; OnPropertyChanged(); OnPropertyChanged(nameof(CollapseIcon)); UpdateCollapseState(); }
    }

    public DropShadowEffect CardShadow { get; } = new()
    {
        Color = Colors.Black,
        Opacity = 0.35,
        BlurRadius = 24,
        ShadowDepth = 6,
        Direction = 270
    };

    #endregion

    public CardModel Model => _model;

    public FloatingCard(CardModel model, ConfigService configService, FileSyncService syncService)
    {
        _model = model;
        _configService = configService;
        _syncService = syncService;

        InitializeComponent();
        DataContext = this;

        // 从模型恢复状态
        Left = model.Position.X;
        Top = model.Position.Y;
        Width = model.Size.Width;
        Height = model.Size.Height;
        Opacity = model.Opacity;

        CardName = model.Name;
        TypeLabel.Text = model.IsTarget ? "目标收纳盒" : "映射收纳盒";

        // 目标收纳盒显示绑定路径
        if (model.IsTarget && !string.IsNullOrWhiteSpace(model.BindPath))
        {
            BindPathBar.Visibility = Visibility.Visible;
            BindPathText.Text = model.BindPath;
        }

        // 加载内容项
        ReloadItems();

        Loaded += OnLoaded;
        LostFocus += OnLostFocus;
        LocationChanged += (s, e) => SavePosition();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _windowHandle = new WindowInteropHelper(this).Handle;

        // 毛玻璃效果
        if (_model.Acrylic)
        {
            WindowInterop.EnableBestBackdrop(_windowHandle, acrylic: true);
        }
        WindowInterop.SetRoundCorners(_windowHandle, small: false);
        WindowInterop.SetTopmost(_windowHandle, true);

        // 如果是目标收纳盒且绑定了目录，注册文件监听
        if (_model.IsTarget && _model.IsBound)
        {
            _syncService.CardContentChanged += OnSyncContentChanged;
            _syncService.RegisterCard(_model);
        }
    }

    /// <summary>失去焦点时淡化</summary>
    private void OnLostFocus(object? sender, EventArgs e)
    {
        // 可以在这里加焦点动画
    }

    #region 拖拽

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            _isDragging = true;
            _dragStart = e.GetPosition(this);
            CaptureMouse();
        }
    }

    private void OnTitleBarMouseMove(object sender, MouseEventArgs e)
    {
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
        {
            var pos = e.GetPosition(this);
            var dx = pos.X - _dragStart.X;
            var dy = pos.Y - _dragStart.Y;

            Left += dx;
            Top += dy;
        }
        else
        {
            _isDragging = false;
            ReleaseMouseCapture();
        }
    }

    #endregion

    #region 缩放

    private void OnResizeStart(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            _isResizing = true;
            _resizeStart = e.GetPosition(this);
            _resizeOriginalSize = new System.Windows.Size(Width, Height);
            CaptureMouse();
            MouseMove += OnResizeMouseMove;
            MouseUp += OnResizeMouseUp;
        }
    }

    private void OnResizeMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isResizing) return;

        var pos = e.GetPosition(this);
        var dx = pos.X - _resizeStart.X;
        var dy = pos.Y - _resizeStart.Y;

        var newWidth = Math.Max(200, _resizeOriginalSize.Width + dx);
        var newHeight = Math.Max(120, _resizeOriginalSize.Height + dy);

        Width = newWidth;
        Height = newHeight;

        _model.Size.Width = newWidth;
        _model.Size.Height = newHeight;
    }

    private void OnResizeMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isResizing = false;
        ReleaseMouseCapture();
        MouseMove -= OnResizeMouseMove;
        MouseUp -= OnResizeMouseUp;
        NotifyChanged();
    }

    #endregion

    #region 折叠

    private void OnTitleDoubleClick(object sender, MouseButtonEventArgs e)
    {
        IsCollapsed = !IsCollapsed;
    }

    private void OnCollapseClick(object sender, RoutedEventArgs e)
    {
        IsCollapsed = !IsCollapsed;
    }

    private void UpdateCollapseState()
    {
        if (_isCollapsed)
        {
            Height = 36; // 仅显示标题栏
            MinHeight = 36;
            MaxHeight = 36;
        }
        else
        {
            MinHeight = 120;
            MaxHeight = double.PositiveInfinity;
            Height = _model.Size.Height;
        }
        NotifyChanged();
    }

    #endregion

    #region 项目管理

    /// <summary>从模型重新加载项目到 UI</summary>
    private void ReloadItems()
    {
        ItemsPanel.Children.Clear();

        foreach (var item in _model.Items)
        {
            if (item.IsSeparator)
            {
                ItemsPanel.Children.Add(CreateSeparator());
                continue;
            }

            ItemsPanel.Children.Add(CreateItemButton(item));
        }

        // 如果目标收纳盒绑定了目录但还没有内容，从目录扫描填充
        if (_model.IsTarget && _model.IsBound && _model.Items.Count == 0)
        {
            SyncFromDirectory();
        }
    }

    /// <summary>创建一个图标项按钮</summary>
    private Button CreateItemButton(CardItem item)
    {
        var btn = new Button
        {
            Style = (Style)FindResource("CardItemStyle"),
            Width = 64,
            Height = 72,
            Margin = new Thickness(3),
            Tag = item,
            ToolTip = item.Type == "url" ? item.Url : item.TargetPath
        };

        // 图标
        var iconBorder = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(10),
            Background = (Brush)FindResource("AccentSoftBrush"),
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var iconText = new TextBlock
        {
            FontSize = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource("TextPrimaryBrush")
        };
        iconText.Text = item.Type switch
        {
            "shortcut" => "⚡",
            "file" => "📄",
            "folder" => "📁",
            "url" => "🌐",
            _ => "📄"
        };
        iconBorder.Child = iconText;

        // 名称
        var nameText = new TextBlock
        {
            Text = item.Name,
            FontSize = 10,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 60,
            Margin = new Thickness(0, 4, 0, 0)
        };

        var stack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2)
        };
        stack.Children.Add(iconBorder);
        stack.Children.Add(nameText);

        btn.Content = stack;
        btn.Click += (s, e) => OnItemClick(item);
        btn.MouseRightButtonDown += (s, e) => OnItemRightClick(item, btn);

        return btn;
    }

    /// <summary>创建分隔线</summary>
    private Border CreateSeparator()
    {
        return new Border
        {
            Width = 56,
            Height = 1,
            Background = (Brush)FindResource("BorderBrush"),
            Margin = new Thickness(8, 4, 8, 4),
            HorizontalAlignment = HorizontalAlignment.Center
        };
    }

    /// <summary>点击项目 → 打开</summary>
    private void OnItemClick(CardItem item)
    {
        try
        {
            switch (item.Type)
            {
                case "url":
                    if (!string.IsNullOrWhiteSpace(item.Url))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = item.Url,
                            UseShellExecute = true
                        });
                    break;
                case "shortcut":
                case "file":
                case "folder":
                    if (!string.IsNullOrWhiteSpace(item.TargetPath))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = item.TargetPath,
                            UseShellExecute = true
                        });
                    break;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FloatingCard] 打开失败: {ex.Message}");
        }
    }

    /// <summary>右键项目 → 菜单</summary>
    private void OnItemRightClick(CardItem item, Button btn)
    {
        var menu = new ContextMenu();

        menu.Items.Add(new MenuItem
        {
            Header = "打开",
            FontWeight = FontWeights.SemiBold,
            Icon = new TextBlock { Text = "▶", Margin = new Thickness(0,0,4,0) }
        });
        ((MenuItem)menu.Items[0]).Click += (s, e) => OnItemClick(item);

        if (item.TargetPath != null)
        {
            menu.Items.Add(new MenuItem
            {
                Header = "打开文件位置",
                Icon = new TextBlock { Text = "📂", Margin = new Thickness(0,0,4,0) }
            });
            ((MenuItem)menu.Items[^1]).Click += (s, e) =>
            {
                var dir = Path.GetDirectoryName(item.TargetPath);
                if (dir != null)
                    System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{item.TargetPath}\"");
            };
        }

        menu.Items.Add(new Separator());

        var removeItem = new MenuItem
        {
            Header = "从卡片移除",
            Icon = new TextBlock { Text = "✕", Foreground = (Brush)FindResource("DangerBrush"), Margin = new Thickness(0,0,4,0) }
        };
        removeItem.Click += (s, e) =>
        {
            _model.Items.Remove(item);
            ReloadItems();
            NotifyChanged();
        };
        menu.Items.Add(removeItem);

        // 如果是目标收纳盒，还需要同步删除真实文件
        if (_model.IsTarget && _model.IsBound && item.TargetPath != null &&
            (item.Type == "file" || item.Type == "folder"))
        {
            var deleteFile = new MenuItem
            {
                Header = "删除源文件（到回收站）",
                Foreground = (Brush)FindResource("DangerBrush"),
                Icon = new TextBlock { Text = "🗑", Margin = new Thickness(0,0,4,0) }
            };
            deleteFile.Click += (s, e) =>
            {
                _syncService.DeleteFile(item.TargetPath);
                _model.Items.Remove(item);
                ReloadItems();
                NotifyChanged();
            };
            menu.Items.Add(deleteFile);
        }

        btn.ContextMenu = menu;
        menu.IsOpen = true;
    }

    /// <summary>从绑定目录同步文件到卡片</summary>
    private void SyncFromDirectory()
    {
        if (!_model.IsBound) return;

        var files = _syncService.ScanDirectory(_model.BindPath!);
        _model.Items.Clear();

        foreach (var filePath in files)
        {
            _model.Items.Add(CardItem.FromPath(filePath));
        }

        ReloadItems();
    }

    /// <summary>外部文件变更时同步刷新</summary>
    private void OnSyncContentChanged(string cardId)
    {
        if (cardId == _model.Id)
        {
            Dispatcher.Invoke(() =>
            {
                SyncFromDirectory();
            });
        }
    }

    #endregion

    #region 添加项目

    /// <summary>点击"+"添加按钮</summary>
    private void OnAddItemClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();

        var addFile = new MenuItem { Header = "添加文件/快捷方式...", Icon = new TextBlock { Text = "📄", Margin = new Thickness(0,0,4,0) } };
        addFile.Click += (s, args) => AddFileItem();
        menu.Items.Add(addFile);

        var addFolder = new MenuItem { Header = "添加文件夹...", Icon = new TextBlock { Text = "📁", Margin = new Thickness(0,0,4,0) } };
        addFolder.Click += (s, args) => AddFolderItem();
        menu.Items.Add(addFolder);

        var addUrl = new MenuItem { Header = "添加网址...", Icon = new TextBlock { Text = "🌐", Margin = new Thickness(0,0,4,0) } };
        addUrl.Click += (s, args) => AddUrlItem();
        menu.Items.Add(addUrl);

        menu.Items.Add(new Separator());

        var addSeparator = new MenuItem { Header = "添加分隔线" };
        addSeparator.Click += (s, args) =>
        {
            _model.Items.Add(new CardItem { Type = "separator", Name = "---" });
            ReloadItems();
            NotifyChanged();
        };
        menu.Items.Add(addSeparator);

        // 如果是目标收纳盒，增加选项
        if (_model.IsTarget)
        {
            menu.Items.Add(new Separator());
            var syncNow = new MenuItem { Header = "从目录同步", Icon = new TextBlock { Text = "🔄", Margin = new Thickness(0,0,4,0) } };
            syncNow.Click += (s, args) => SyncFromDirectory();
            menu.Items.Add(syncNow);
        }

        menu.IsOpen = true;
    }

    private void AddFileItem()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择文件或快捷方式",
            Multiselect = true,
            Filter = "所有文件 (*.*)|*.*|快捷方式 (*.lnk)|*.lnk|可执行文件 (*.exe)|*.exe"
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (var filePath in dialog.FileNames)
            {
                // 如果是目标收纳盒，复制文件到绑定目录
                if (_model.IsTarget && _model.IsBound)
                {
                    var syncMode = _model.SyncMode == "move" ? SyncMode.Move : SyncMode.Copy;
                    var destPath = _syncService.AddFileToTargetCard(_model.Id, filePath, syncMode).Result;
                    if (destPath != null)
                    {
                        _model.Items.Add(CardItem.FromPath(destPath));
                    }
                }
                else
                {
                    _model.Items.Add(CardItem.FromPath(filePath));
                }
            }
            ReloadItems();
            NotifyChanged();
        }
    }

    private void AddFolderItem()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择文件夹"
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            _model.Items.Add(CardItem.FromPath(dialog.SelectedPath));
            ReloadItems();
            NotifyChanged();
        }
    }

    private void AddUrlItem()
    {
        var inputDialog = new TextInputDialog("添加网址", "网址:", "https://");
        if (inputDialog.ShowDialog() == true)
        {
            _model.Items.Add(CardItem.FromUrl(inputDialog.InputText, inputDialog.InputText));
            ReloadItems();
            NotifyChanged();
        }
    }

    #endregion

    #region 保存

    private void SavePosition()
    {
        _model.Position.X = Left;
        _model.Position.Y = Top;
    }

    private void NotifyChanged()
    {
        CardChanged?.Invoke(this);
    }

    #endregion

    #region 关闭

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        // 取消注册文件监听
        if (_model.IsTarget)
        {
            _syncService.CardContentChanged -= OnSyncContentChanged;
            _syncService.UnregisterCard(_model.Id);
        }

        CardClosed?.Invoke(this);
        base.OnClosed(e);
    }

    #endregion

    #region 菜单

    private void OnMenuClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();

        var rename = new MenuItem { Header = "重命名", Icon = new TextBlock { Text = "✎", Margin = new Thickness(0,0,4,0) } };
        rename.Click += (s, args) =>
        {
            var input = new TextInputDialog("重命名卡片", "名称:", _model.Name);
            if (input.ShowDialog() == true)
            {
                CardName = input.InputText;
                NotifyChanged();
            }
        };
        menu.Items.Add(rename);

        // 目标收纳盒的绑定设置
        if (_model.IsTarget)
        {
            var bind = new MenuItem { Header = "设置绑定目录...", Icon = new TextBlock { Text = "📂", Margin = new Thickness(0,0,4,0) } };
            bind.Click += (s, args) =>
            {
                var dialog = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = "选择绑定的物理目录",
                    SelectedPath = _model.BindPath ?? ""
                };
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _model.BindPath = dialog.SelectedPath;
                    BindPathBar.Visibility = Visibility.Visible;
                    BindPathText.Text = _model.BindPath;

                    // 重新注册监听
                    _syncService.UnregisterCard(_model.Id);
                    _syncService.RegisterCard(_model);

                    // 同步
                    SyncFromDirectory();
                    NotifyChanged();
                }
            };
            menu.Items.Add(bind);
        }

        menu.Items.Add(new Separator());

        var topmost = new MenuItem { Header = "置顶显示", IsCheckable = true, IsChecked = true };
        topmost.Click += (s, args) =>
        {
            Topmost = topmost.IsChecked;
            if (_windowHandle != IntPtr.Zero)
                WindowInterop.SetTopmost(_windowHandle, topmost.IsChecked);
        };
        menu.Items.Add(topmost);

        var opacity = new MenuItem { Header = "透明度调节" };
        menu.Items.Add(opacity);

        var slider = new Slider
        {
            Minimum = 0.3, Maximum = 1.0, Value = Opacity,
            Width = 120, Margin = new Thickness(4)
        };
        slider.ValueChanged += (s, args) =>
        {
            Opacity = slider.Value;
            _model.Opacity = slider.Value;
            NotifyChanged();
        };
        opacity.Items.Add(new ContentControl { Content = slider });

        menu.Items.Add(new Separator());

        var delete = new MenuItem
        {
            Header = "删除卡片",
            Foreground = (Brush)FindResource("DangerBrush"),
            Icon = new TextBlock { Text = "🗑", Margin = new Thickness(0,0,4,0) }
        };
        delete.Click += (s, args) => Close();
        menu.Items.Add(delete);

        menu.IsOpen = true;
    }

    #endregion

    #region INotifyPropertyChanged

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    #endregion
}
