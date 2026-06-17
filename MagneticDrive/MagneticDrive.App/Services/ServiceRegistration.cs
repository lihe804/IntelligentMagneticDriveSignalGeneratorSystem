using MagneticDrive.Models;
using MagneticDrive.Services.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MagneticDrive.Services;

/// <summary>
/// DI 容器注册配置。在 App.OnStartup 中调用 ConfigureServices。
/// 集中管理所有服务的生命周期和依赖关系。
/// </summary>
public static class ServiceRegistration
{
    /// <summary>
    /// 配置并构建 DI 容器。
    /// </summary>
    /// <param name="basePath">应用程序基础目录，用于 settings.xml 路径</param>
    /// <returns>已构建的 IServiceProvider</returns>
    public static IServiceProvider Configure(string basePath)
    {
        var services = new ServiceCollection();

        // ── 配置服务（先加载，因为 SystemSettings 是其他服务的依赖）──
        var configService = new ConfigurationService(basePath);
        var settings = configService.Load();
        var logStore = new ApplicationLogStore();

        // ── 基础设施层：Singleton ──
        services.AddSingleton<IConfigurationService>(configService);
        services.AddSingleton(settings);
        services.AddSingleton(logStore);
        services.AddSingleton<ISerialPortService, SerialPortService>();
        services.AddSingleton<IScpiProtocolService, ScpiProtocolService>();
        services.AddSingleton<DeviceSessionService>();

        // ── 日志 ──
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.SetMinimumLevel(LogLevel.Debug);
            builder.AddProvider(new FileLoggerProvider(basePath));
            builder.AddProvider(new UiStatusLoggerProvider(logStore));
        });

        // ── ViewModel 层：Transient ──
        services.AddTransient<ViewModels.MainViewModel>();
        services.AddTransient<ViewModels.RotationViewModel>();
        services.AddTransient<ViewModels.RollingViewModel>();
        services.AddTransient<ViewModels.ConicalSwingViewModel>();
        services.AddTransient<ViewModels.ShakingSwingViewModel>();
        services.AddTransient<ViewModels.HelicalViewModel>();
        services.AddTransient<ViewModels.DirectionalViewModel>();
        services.AddTransient<ViewModels.RealTimeViewModel>();
        services.AddTransient<ViewModels.SettingsViewModel>();

        return services.BuildServiceProvider();
    }
}
