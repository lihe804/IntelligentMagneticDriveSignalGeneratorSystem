using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 锥形摆动运动模式 ViewModel。
/// 物理原理：在正交平面内产生旋转磁场的同时，沿选定轴施加恒定偏置磁场。
/// 旋转磁场分量使粒子绕轴旋转，偏置磁场分量使粒子倾斜，
/// 两者叠加后粒子的磁矩轨迹呈锥形，实现锥形摆动运动。
/// 例如选择 X 轴时：Y/Z 通道产生旋转磁场，X 通道输出直流偏置。
/// </summary>
public partial class ConicalSwingViewModel : MotionModeViewModel
{
    /// <summary>锥形摆动的对称轴（偏置磁场方向），正交平面内产生旋转磁场</summary>
    [ObservableProperty] private Axis _selectedAxis = Axis.X;

    /// <summary>旋转磁场的旋转方向</summary>
    [ObservableProperty] private RotationDirection _direction = RotationDirection.Forward;

    /// <summary>旋转磁场分量的目标强度 (mT)，决定锥角大小</summary>
    [ObservableProperty] private double _magneticField;

    /// <summary>旋转磁场的频率 (Hz)，决定摆动速度</summary>
    [ObservableProperty] private double _frequency;

    /// <summary>沿选定轴的偏置磁场强度 (mT)，决定锥形倾斜程度</summary>
    [ObservableProperty] private double _offsetField;

    /// <summary>旋转磁场分量允许的最大强度 (mT)</summary>
    [ObservableProperty] private double _maxMagneticField;

    /// <summary>偏置磁场允许的最大强度 (mT)</summary>
    [ObservableProperty] private double _maxOffsetField;

    /// <summary>当前磁场下允许的最大频率 (Hz)</summary>
    [ObservableProperty] private double _maxFrequency = 1000;

    public ConicalSwingViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings, DeviceSessionService? session = null)
        : base(serialPort, protocol, settings, session)
    {
        UpdateLimits();
    }

    partial void OnSelectedAxisChanged(Axis value) => UpdateLimits();
    partial void OnMagneticFieldChanged(double value) { if (value > 0) UpdateMaxFrequency(); }

    /// <summary>
    /// 开始输出锥形摆动磁场。
    /// 同时设置旋转磁场（两正交通道正弦波）和偏置磁场（选定轴直流输出）。
    /// </summary>
    protected override (bool Valid, string? Message) ValidateInput()
    {
        var baseResult = base.ValidateInput();
        if (!baseResult.Valid) return baseResult;

        if (MagneticField <= 0) return (false, "旋转磁场幅值必须大于 0。");
        if (Frequency <= 0) return (false, "频率必须大于 0。");
        if (MagneticField > MaxMagneticField) return (false, $"旋转磁场幅值超出安全范围（最大 {MaxMagneticField:F3} mT），请降低后重试。");
        if (Frequency > MaxFrequency) return (false, $"频率超出安全范围（最大 {MaxFrequency:F3} Hz），请降低后重试。");

        // 偏置磁场校验
        if (Math.Abs(OffsetField) > MaxOffsetField) return (false, $"偏置磁场超出安全范围（最大 ±{MaxOffsetField:F3} mT），请降低后重试。");

        return (true, null);
    }

    [RelayCommand]
    private async Task StartOutputAsync()
    {
        if (!CheckValidOrWarn()) return;

        var (deviceA, powerA, deviceB, powerB, offsetDevice, offsetPower) = GetAxisConfig();
        var resultA = CalculateAxis(Axis.X, MagneticField, deviceA, powerA, Frequency);
        var resultB = CalculateAxis(Axis.X, MagneticField, deviceB, powerB, Frequency);
        if (!ValidateCalculationOrWarn(resultA, resultB)) return;

        // 偏置磁场使用极低频率（0.001Hz）近似直流，因为 CalculateVoltage 需要频率参数计算感抗
        double offsetVoltage = CalculateDcVoltage(OffsetField, offsetDevice, offsetPower);

        await RunOutputAsync(
            "锥形摆动",
            ct => Protocol.SetConicalSwing(
                SelectedAxis,
                Direction,
                Frequency,
                offsetVoltage,
                resultA.SignalGeneratorVoltageVpp,
                resultB.SignalGeneratorVoltageVpp,
                resultA.PhaseAngleDegree,
                resultB.PhaseAngleDegree,
                ct),
            () => SetActiveChannels(1, 2, 3));
    }

    /// <summary>切换旋转方向</summary>
    [RelayCommand]
    private void ToggleDirection()
    {
        Direction = Direction == RotationDirection.Forward ? RotationDirection.Reverse : RotationDirection.Forward;
    }

    private void UpdateLimits()
    {
        var (deviceA, _, deviceB, _, offsetDevice, _) = GetAxisConfig();
        MaxMagneticField = GetMaxMagneticField(deviceA, deviceB);
        MaxOffsetField = offsetDevice.CoilConstant * offsetDevice.MaxCurrent;
        UpdateMaxFrequency();
    }

    private void UpdateMaxFrequency()
    {
        if (MagneticField <= 0) { MaxFrequency = 1000; return; }
        var (deviceA, powerA, deviceB, powerB, _, _) = GetAxisConfig();
        MaxFrequency = Math.Min(
            GetMaxFrequency(MagneticField, deviceA, powerA),
            GetMaxFrequency(MagneticField, deviceB, powerB));
    }

    /// <summary>
    /// 获取锥形摆动的三通道配置：两个旋转通道 + 一个偏置通道。
    /// 选定轴作为偏置方向（直流输出），其正交平面的两个轴产生旋转磁场。
    /// X 轴模式 → Y/Z 旋转 + X 偏置；
    /// Y 轴模式 → X/Z 旋转 + Y 偏置；
    /// Z 轴模式 → X/Y 旋转 + Z 偏置。
    /// </summary>
    private (AxisParameters, PowerAxisParameters, AxisParameters, PowerAxisParameters, AxisParameters, PowerAxisParameters) GetAxisConfig()
    {
        return SelectedAxis switch
        {
            Axis.X => (Settings.Device.Y, Settings.Power.Y, Settings.Device.Z, Settings.Power.Z, Settings.Device.X, Settings.Power.X),
            Axis.Y => (Settings.Device.X, Settings.Power.X, Settings.Device.Z, Settings.Power.Z, Settings.Device.Y, Settings.Power.Y),
            _ => (Settings.Device.X, Settings.Power.X, Settings.Device.Y, Settings.Power.Y, Settings.Device.Z, Settings.Power.Z)
        };
    }
}
