using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 滚动运动模式 ViewModel。
/// 物理原理：与旋转模式类似，使用两通道正弦波产生旋转磁场，
/// 但滚动模式的轴对选择不同——选定轴参与旋转（而非作为旋转轴），
/// Z 轴始终作为第二通道参与（X 或 Y 模式），或 X/Y 组合（Z 模式）。
/// 这使得磁性粒子在表面上产生滚动而非原地旋转。
/// </summary>
public partial class RollingViewModel : MotionModeViewModel
{
    /// <summary>滚动方向轴选择，决定滚动运动的方向</summary>
    [ObservableProperty] private Axis _selectedAxis = Axis.X;

    /// <summary>滚动方向（正向/反向）</summary>
    [ObservableProperty] private RotationDirection _direction = RotationDirection.Forward;

    /// <summary>用户设定的目标磁场强度 (mT)</summary>
    [ObservableProperty] private double _magneticField;

    /// <summary>用户设定的滚动频率 (Hz)</summary>
    [ObservableProperty] private double _frequency;

    /// <summary>当前轴配置下允许的最大磁场强度 (mT)</summary>
    [ObservableProperty] private double _maxMagneticField;

    /// <summary>当前磁场强度下允许的最大频率 (Hz)</summary>
    [ObservableProperty] private double _maxFrequency = 1000;

    public RollingViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings, DeviceSessionService? session = null)
        : base(serialPort, protocol, settings, session)
    {
        UpdateLimits();
    }

    /// <summary>切换轴时重新计算参数限制</summary>
    partial void OnSelectedAxisChanged(Axis value) => UpdateLimits();

    /// <summary>磁场变化时更新频率上限</summary>
    partial void OnMagneticFieldChanged(double value) { if (value > 0) UpdateMaxFrequency(); }

    /// <summary>
    /// 开始输出滚动磁场。计算两通道电压并下发旋转磁场指令。
    /// 滚动与旋转在协议层使用相同的 SetRotation 指令，区别在于轴对的选择方式。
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

        var protocolAxis = ToProtocolRotationAxis(SelectedAxis);
        await RunOutputAsync(
            "滚动运动",
            ct => Protocol.SetRotation(
                protocolAxis,
                Direction,
                Frequency,
                resultA.SignalGeneratorVoltageVpp,
                resultB.SignalGeneratorVoltageVpp,
                resultA.PhaseAngleDegree,
                resultB.PhaseAngleDegree,
                ct),
            () => SetActiveChannelsForRotationAxis(protocolAxis));
    }

    /// <summary>切换滚动方向</summary>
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
    /// 获取滚动模式的轴对配置。
    /// 与旋转模式不同，滚动模式中选定轴本身参与磁场合成：
    /// X 模式 → X 轴 + Z 轴（在 XZ 平面滚动）；
    /// Y 模式 → Y 轴 + Z 轴（在 YZ 平面滚动）；
    /// Z 模式 → X 轴 + Y 轴（在 XY 平面滚动）。
    /// </summary>
    private (AxisParameters, PowerAxisParameters, AxisParameters, PowerAxisParameters) GetAxisPair()
    {
        return SelectedAxis switch
        {
            Axis.X => (Settings.Device.X, Settings.Power.X, Settings.Device.Z, Settings.Power.Z),
            Axis.Y => (Settings.Device.Y, Settings.Power.Y, Settings.Device.Z, Settings.Power.Z),
            _ => (Settings.Device.X, Settings.Power.X, Settings.Device.Y, Settings.Power.Y)
        };
    }

    private static Axis ToProtocolRotationAxis(Axis rollingAxis)
    {
        return rollingAxis switch
        {
            Axis.X => Axis.Y, // Protocol Axis.Y uses CH1(X) + CH3(Z)
            Axis.Y => Axis.X, // Protocol Axis.X uses CH2(Y) + CH3(Z)
            _ => Axis.Z       // Protocol Axis.Z uses CH1(X) + CH2(Y)
        };
    }
}
