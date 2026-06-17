using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MagneticDrive.Services;
using MagneticDrive.ViewModels;
using MagneticDrive.Views;

namespace MagneticDrive;

/// <summary>
/// WPF 应用程序入口。
/// </summary>
public partial class App : Application
{
    private static readonly TimeSpan ExitCleanupTimeout = TimeSpan.FromSeconds(3);

    public static IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        // 全局未处理异常捕获，防止闪退时看不到错误信息
        DispatcherUnhandledException += (_, args) =>
        {
            Services?.GetService<ILogger<App>>()?.LogError(args.Exception, "全局未处理异常");
            ThemedMessageBox.Show(args.Exception.ToString(), "未处理的异常", MessageBoxImage.Error);
            args.Handled = true;
        };

        base.OnStartup(e);

        try
        {
            var basePath = AppDomain.CurrentDomain.BaseDirectory;

            // ── 授权检查 ──
            var licenseService = new LicenseService(basePath);
            var license = licenseService.Load();
            if (!licenseService.IsLicenseValid(license, out var licenseStatus))
            {
                var activationWindow = new ActivationWindow(licenseService, licenseStatus);
                var result = activationWindow.ShowDialog();
                if (result != true)
                {
                    Shutdown();
                    return;
                }
            }

            // ── DI 容器 ──
            Services = ServiceRegistration.Configure(basePath);
            Services.GetRequiredService<ILogger<App>>().LogInformation("应用启动成功");

            var mainWindow = new MainWindow
            {
                DataContext = Services.GetRequiredService<MainViewModel>()
            };
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            Services?.GetService<ILogger<App>>()?.LogError(ex, "应用启动失败");
            ThemedMessageBox.Show(ex.ToString(), "启动失败", MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        var logger = Services?.GetService<ILogger<App>>();

        try
        {
            var session = Services?.GetService<DeviceSessionService>();
            if (session is { IsOutputting: true })
            {
                using var cleanupCts = new CancellationTokenSource(ExitCleanupTimeout);
                session.StopOutputAsync(cleanupCts.Token).GetAwaiter().GetResult();
            }
        }
        catch (OperationCanceledException ex)
        {
            logger?.LogWarning(ex, "Exit cleanup timed out while stopping output.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Exit cleanup failed while stopping output.");
        }

        try
        {
            if (Services is IAsyncDisposable asyncDisposable)
                asyncDisposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
            else if (Services is IDisposable disposable)
                disposable.Dispose();
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Service disposal failed during application exit.");
        }

        base.OnExit(e);
    }
}
