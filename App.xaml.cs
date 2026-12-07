using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Abo.IconCacheTool;

/// <summary>
/// 应用程序入口，集中记录启动与 UI 线程异常便于排查。
/// </summary>
public partial class App : System.Windows.Application
{
    /// <summary>
    /// 记录未处理异常到 exe 同目录 error.log。
    /// </summary>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            var log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log");
            File.AppendAllText(log, $"[{DateTime.Now:HH:mm:ss}] {e.Exception}\r\n\r\n");
        }
        catch
        {
            // 日志写入失败不覆盖原异常。
        }

        MessageBox.Show(e.Exception.Message, "发生错误", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        base.OnStartup(e);
    }
}
