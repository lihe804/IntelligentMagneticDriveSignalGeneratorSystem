using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 螺旋运动模式 ViewModel。
/// 物理原理：与旋转模式相同的双通道旋转磁场驱动，但应用场景不同——
/// 螺旋运动用于驱动螺旋形磁性微机器人，旋转磁场使其绕自身轴旋转，
/// 结合螺旋结构的推进效应实现直线前进（类似螺旋桨原理）。
/// 在协议层复用 SetRotation 指令，物理区别在于被驱动对象的几何形状。
/// </summary>
public partial class HelicalViewModel : MotionModeViewModel
{
    /// <summary>螺旋前进方向轴，正交平面内产生旋转磁场驱动螺旋推进</summary>
    [ObservableProperty] private Axis _selectedAxis = Axis.X;

    /// <summary>旋转方向，决定螺旋前进还是后退</summary>
    [ObservableProperty] private RotationDirection _direction = RotationDirection.Forward;

    /// <summary>用户设定的目标磁场强度 (mT)</summary>
    [ObservableProperty] private double _magneticField;

    /// <summary>用户设定的旋转频率 (Hz)，影响螺旋推进速度</summary>
    [ObservableProperty] private double _frequency;

    /// <summary>当前轴配置下允许的最大磁场强度 (mT)</summary>
    [ObservableProperty] private double _maxMagneticField;

    /// <summary>当前磁场下允许的最大频率 (Hz)</summary>
    [ObservableProperty] private double _maxFrequency = 1000;

    public HelicalViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings, DeviceSessionService? session = null)
        : base(serialPort, protocol, settings, session)
    {
        UpdateLimits();
    }

    partial void OnSelectedAxisChanged(Axis value) => UpdateLimits();
    partial void OnMagneticFieldChanged(double value) { if (value > 0) UpdateMaxFrequency(); }

    /// <summary>
    /// 开始输出螺旋驱动磁场。复用旋转磁场协议指令，
    /// 因为螺旋推进的磁场控制方式与旋转完全相同。
    /// </summary>
    protected override (bool Valid, string? Message) ValidateInput()
    {
        var baseResult = base.ValidateInput();
        if (!baseResult.Valid) return baseResult;

        if (MagneticField <= 0) return (false, "磁场幅值必须大于 0。");
        if (Frequency <= 0) return (false, "频率必须大于 0。");
        if (MagneticField > MaxMagneticField) return (false, $"磁场幅值超出安全范围（最大 {MaxMagneticField:F3} mT），请降低后重试。");
        if (Frequency > MaxFrequency) return (false, $"频率超出安全范围（最大 {MaxFrequency:F3} Hz），请降低后重试。");

        return (true, null);
    }

    [RelayCommand]
    private async Task StartOutputAsync()
    {
        if (!CheckValidOrWarn()) return;

        var (deviceA, powerA, deviceB, powerB) = GetAxisPair();
        var resultA = CalculateAxis(Axis.X, MagneticField, deviceA, powerA, Frequency);
        var resultB = CalculateAxis(Axis.X, MagneticField, deviceB, powerB, Frequency);
        if (!ValidateCalculationOrWarn(resultA, resultB)) return;

        // 复用旋转磁场协议，螺旋推进的物理区别在于被驱动对象而非磁场本身
        await RunOutputAsync(
            "螺旋运动",
            ct => Protocol.SetRotation(
                SelectedAxis,
                Direction,
                Frequency,
                resultA.SignalGeneratorVoltageVpp,
                resultB.SignalGeneratorVoltageVpp,
                resultA.PhaseAngleDegree,
                resultB.PhaseAngleDegree,
                ct),
            () => SetActiveChannelsForRotationAxis(SelectedAxis));
    }

    /// <summary>切换旋转方向（对应螺旋前进/后退）</summary>
    [RelayCommand]
    private void ToggleDirection()
    {
        Direction = Direction == RotationDirection.Forward ? RotationDirection.Reverse : RotationDirection.Forward;
    }

    private void UpdateLimits()
    {
        var (deviceA, _, deviceB, _) = GetAxisPair();
        MaxMagneticField = GetMaxMagneticField(deviceA, deviceB);
        UpdateMaxFrequency();
    }

    private void UpdateMaxFrequency()
    {
        if (MagneticField <= 0) { MaxFrequency = 1000; return; }
        var (deviceA, powerA, deviceB, powerB) = GetAxisPair();
        MaxFrequency = Math.Min(
            GetMaxFrequency(MagneticField, deviceA, powerA),
            GetMaxFrequency(MagneticField, deviceB, powerB));
    }

    /// <summary>
    /// 获取螺旋推进方向的正交通道对。
    /// 与旋转模式相同的轴对映射逻辑：选定轴为推进方向，正交平面产生旋转磁场。
    /// </summary>
    private (AxisParameters, PowerAxisParameters, AxisParameters, PowerAxisParameters) GetAxisPair()
    {
        return SelectedAxis switch
        {
            Axis.X => (Settings.Device.Y, Settings.Power.Y, Settings.Device.Z, Settings.Power.Z),
            Axis.Y => (Settings.Device.X, Settings.Power.X, Settings.Device.Z, Settings.Power.Z),
            _ => (Settings.Device.X, Settings.Power.X, Settings.Device.Y, Settings.Power.Y)
        };
    }
}
