using System.Windows;

namespace DeskFlow;

/// <summary>应用程序入口</summary>
public partial class App : Application
{
    private MainWindow? _mainWindow;

    private void OnStartup(object sender, StartupEventArgs e)
    {
        // 确保 WPF 使用 System.Windows.Forms 兼容
        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

        // 启动主窗口（托盘）
        _mainWindow = new MainWindow();

        // 注册全局异常处理
        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            var ex = args.ExceptionObject as Exception;
            System.Diagnostics.Debug.WriteLine($"[FATAL] {ex?.Message}");
            System.Diagnostics.Debug.WriteLine($"[FATAL] {ex?.StackTrace}");
        };

        DispatcherUnhandledException += (s, args) =>
        {
            System.Diagnostics.Debug.WriteLine($"[Dispatcher Error] {args.Exception.Message}");
            args.Handled = true;
        };
    }
}
