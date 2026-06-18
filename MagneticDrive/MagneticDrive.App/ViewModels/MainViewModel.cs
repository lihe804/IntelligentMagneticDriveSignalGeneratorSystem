using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;
using MagneticDrive.Services.Logging;
using MagneticDrive.Views;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 主窗口 ViewModel，负责管理左侧导航菜单、全局设备连接和当前内容视图。
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly IServiceProvider _serviceProvider;

    public ApplicationLogStore LogStore { get; }
    public DeviceSessionService Session { get; }

    [ObservableProperty] private ObservableObject? _currentView;
    [ObservableProperty] private MotionMode _currentMode;
    [ObservableProperty] private string _modeDescription = "";

    public MainViewModel(
        IServiceProvider serviceProvider,
        ApplicationLogStore logStore,
        DeviceSessionService session)
    {
        _serviceProvider = serviceProvider;
        LogStore = logStore;
        Session = session;
    }

    [RelayCommand]
    private Task NavigateTo(MotionMode mode)
    {
        if (Session.IsOutputting)
        {
            ThemedMessageBox.Show("当前正在输出，请先点击停止输出后再切换模式。", "安全校验", System.Windows.MessageBoxImage.Warning);
            return Task.CompletedTask;
        }

        CurrentMode = mode;
        ModeDescription = mode switch
        {
            MotionMode.Rotation => "旋转运动：两通道正弦波，90°相位差产生旋转磁场",
            MotionMode.Rolling => "滚动运动：两通道正弦波驱动滚动",
            MotionMode.ConicalSwing => "锥形摆动：旋转磁场 + 偏置磁场",
            MotionMode.ShakingSwing => "正弦摆动：单通道正弦驱动",
            MotionMode.Helical => "螺旋运动：旋转磁场驱动螺旋前进",
            MotionMode.Directional => "定向对齐：三通道直流输出，恒定偏置",
            MotionMode.RealTime => "实时驱动：实时切换轴向和参数",
            _ => ""
        };

        CurrentView = ResolveViewModel(mode);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task ConnectDeviceAsync()
    {
        await Session.ConnectAsync();
    }

    [RelayCommand]
    private async Task StopOutputAsync()
    {
        await Session.StopOutputAsync();
    }

    private ObservableObject? ResolveViewModel(MotionMode mode)
    {
        return mode switch
        {
            MotionMode.Rotation => _serviceProvider.GetService(typeof(RotationViewModel)) as ObservableObject,
            MotionMode.Rolling => _serviceProvider.GetService(typeof(RollingViewModel)) as ObservableObject,
            MotionMode.ConicalSwing => _serviceProvider.GetService(typeof(ConicalSwingViewModel)) as ObservableObject,
            MotionMode.ShakingSwing => _serviceProvider.GetService(typeof(ShakingSwingViewModel)) as ObservableObject,
            MotionMode.Helical => _serviceProvider.GetService(typeof(HelicalViewModel)) as ObservableObject,
            MotionMode.Directional => _serviceProvider.GetService(typeof(DirectionalViewModel)) as ObservableObject,
            MotionMode.RealTime => _serviceProvider.GetService(typeof(RealTimeViewModel)) as ObservableObject,
            _ => null
        };
    }
}
