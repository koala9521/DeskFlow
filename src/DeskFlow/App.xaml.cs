using System.Windows;
using DeskFlow.Features.Common;

namespace DeskFlow;

/// <summary>
/// WPF 应用入口。
/// 这里不承载业务逻辑，只负责：
/// 1. 建立应用生命周期。
/// 2. 挂接全局异常处理。
/// 3. 创建后台主控窗口 MainWindow。
/// </summary>
public partial class App : Application
{
    private MainWindow? _mainWindow;

    /// <summary>
    /// 应用启动时先完成异常处理挂接，再初始化主程序。
    /// 这样一旦启动早期出错，也能看到明确的报错信息，而不是静默退出。
    /// </summary>
    private void OnStartup(object sender, StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                DebugLogger.LogError("Fatal startup exception", ex);
        };

        DispatcherUnhandledException += (_, args) =>
        {
            DebugLogger.LogError("Dispatcher exception", args.Exception);
            MessageBox.Show(
                $"DeskFlow startup failed:\n{args.Exception.Message}",
                "DeskFlow",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

        try
        {
            _mainWindow = new MainWindow();
            MainWindow = _mainWindow;
        }
        catch (Exception ex)
        {
            DebugLogger.LogError("Application startup failed", ex);
            MessageBox.Show(
                $"DeskFlow startup failed:\n{ex.Message}",
                "DeskFlow",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }
}
