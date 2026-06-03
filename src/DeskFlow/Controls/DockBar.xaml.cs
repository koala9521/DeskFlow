using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using DeskFlow.Features.Common;
using DeskFlow.Features.Settings;

namespace DeskFlow.Controls;

/// <summary>
/// 侧边栏 DockBar — 可停靠在屏幕四边，显示固定快捷方式
/// </summary>
public partial class DockBar : Window, INotifyPropertyChanged
{
    private readonly DispatcherTimer _autoHideTimer;
    private bool _isExpanded = true;
    private string _dockPosition = "left";
    private double _dockWidth = 64;
    private bool _autoHideEnabled;
    private IntPtr _windowHandle;

    /// <summary>DockBar 上的项目列表</summary>
    public ObservableCollection<DockItem> Items { get; } = new();

    /// <summary>是否展开</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set { _isExpanded = value; OnPropertyChanged(); UpdateDockLayout(); }
    }

    /// <summary>停靠位置</summary>
    public string DockPosition
    {
        get => _dockPosition;
        set { _dockPosition = value; OnPropertyChanged(); RepositionWindow(); }
    }

    /// <summary>自动隐藏已启用</summary>
    public bool AutoHideEnabled
    {
        get => _autoHideEnabled;
        set { _autoHideEnabled = value; OnPropertyChanged(); }
    }

    public DropShadowEffect DockBarShadow { get; } = new()
    {
        Color = Colors.Black,
        Opacity = 0.4,
        BlurRadius = 20,
        ShadowDepth = 4,
        Direction = 270
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    public DockBar()
    {
        InitializeComponent();
        DataContext = this;

        // 自动隐藏定时器
        _autoHideTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(300)
        };
        _autoHideTimer.Tick += OnAutoHideTick;

        Loaded += OnLoaded;
        MouseEnter += OnMouseEnter;
        MouseLeave += OnMouseLeave;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _windowHandle = new WindowInteropHelper(this).Handle;

        // 应用当前主题
        var configService = new ConfigService();
        var config = configService.Load();
        ThemeManager.ApplyTheme(this, config.Settings.ThemeEnum);

        WindowInterop.SetRoundCorners(_windowHandle, small: false);
        RepositionWindow();
    }

    /// <summary>根据停靠位置重新定位窗口</summary>
    public void RepositionWindow()
    {
        var screenBounds = WindowInterop.GetCursorScreenBounds();

        double x, y, w, h;

        switch (_dockPosition)
        {
            case "left":
                x = screenBounds.Left + 4;
                y = screenBounds.Top + 80;
                w = _dockWidth;
                h = screenBounds.Height - 160;
                // 阴影方向
                DockBarShadow.Direction = 90;
                DockBarShadow.ShadowDepth = 4;
                break;
            case "right":
                x = screenBounds.Right - _dockWidth - 4;
                y = screenBounds.Top + 80;
                w = _dockWidth;
                h = screenBounds.Height - 160;
                DockBarShadow.Direction = 270;
                DockBarShadow.ShadowDepth = 4;
                break;
            case "top":
                x = screenBounds.Left + 200;
                y = screenBounds.Top + 4;
                w = screenBounds.Width - 400;
                h = _dockWidth;
                DockBarShadow.Direction = 180;
                DockBarShadow.ShadowDepth = 4;
                break;
            case "bottom":
                x = screenBounds.Left + 200;
                y = screenBounds.Bottom - _dockWidth - 4;
                w = screenBounds.Width - 400;
                h = _dockWidth;
                DockBarShadow.Direction = 0;
                DockBarShadow.ShadowDepth = 4;
                break;
            default:
                return;
        }

        Left = x;
        Top = y;
        Width = w;
        Height = h;
    }

    /// <summary>加载 DockItem 列表</summary>
    public void LoadItems(IEnumerable<DockItem> items)
    {
        Items.Clear();
        foreach (var item in items)
        {
            Items.Add(item);
        }
    }

    /// <summary>切换展开/收起</summary>
    public void ToggleExpand()
    {
        IsExpanded = !IsExpanded;
    }

    /// <summary>更新布局</summary>
    private void UpdateDockLayout()
    {
        if (_isExpanded)
        {
            if (_dockPosition is "left" or "right")
                Width = _dockWidth;
            else
                Height = _dockWidth;
        }
        else
        {
            // 收起状态：缩为细条
            if (_dockPosition is "left" or "right")
                Width = 8;
            else
                Height = 8;
        }
    }

    /// <summary>鼠标悬停 → 展开</summary>
    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (_autoHideEnabled && !_isExpanded)
        {
            IsExpanded = true;
        }
    }

    /// <summary>鼠标离开 → 延迟收起</summary>
    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (_autoHideEnabled && _isExpanded)
        {
            _autoHideTimer.Start();
        }
    }

    private void OnAutoHideTick(object? sender, EventArgs e)
    {
        _autoHideTimer.Stop();

        // 检查鼠标是否真的离开了 DockBar 区域
        var mousePos = Mouse.GetPosition(this);
        if (mousePos.X < 0 || mousePos.Y < 0 ||
            mousePos.X > ActualWidth || mousePos.Y > ActualHeight)
        {
            IsExpanded = false;
        }
    }

    /// <summary>点击 DockBar 上的项目 → 启动程序或打开文件</summary>
    private void OnDockItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string name)
        {
            var item = Items.FirstOrDefault(i => i.Name == name);
            if (item != null && !string.IsNullOrWhiteSpace(item.TargetPath))
            {
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = item.TargetPath,
                        UseShellExecute = true
                    };
                    System.Diagnostics.Process.Start(psi);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[DockBar] 启动失败: {ex.Message}");
                }
            }
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        // TODO: 打开设置面板
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
