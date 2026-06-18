using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 旋转运动模式 ViewModel。
/// 物理原理：在选定旋转轴的正交平面内，两个通道输出相同频率、90°相位差的正弦波，
/// 合成为匀速旋转磁场，驱动磁性粒子绕指定轴旋转。
/// 例如选择 X 轴旋转时，Y 和 Z 通道输出正弦波，在 YZ 平面产生旋转磁场。
/// </summary>
public partial class RotationViewModel : MotionModeViewModel
{
    /// <summary>旋转轴选择（X/Y/Z），决定哪两个正交通道参与旋转磁场合成</summary>
    [ObservableProperty] private Axis _selectedAxis = Axis.X;

    /// <summary>旋转方向（正向/反向），通过交换两通道相位差的正负来实现</summary>
    [ObservableProperty] private RotationDirection _direction = RotationDirection.Forward;

    /// <summary>用户设定的目标磁场强度 (mT)</summary>
    [ObservableProperty] private double _magneticField;

    /// <summary>用户设定的旋转频率 (Hz)</summary>
    [ObservableProperty] private double _frequency;

    /// <summary>当前轴配置下允许的最大磁场强度 (mT)，用于 UI 输入范围限制</summary>
    [ObservableProperty] private double _maxMagneticField;

    /// <summary>当前磁场强度下允许的最大频率 (Hz)，受功放电压上限约束</summary>
    [ObservableProperty] private double _maxFrequency = 1000;

    public RotationViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings, DeviceSessionService? session = null)
        : base(serialPort, protocol, settings, session)
    {
        // 初始化时根据默认轴计算磁场和频率的允许范围
        UpdateLimits();
    }

    /// <summary>切换旋转轴时重新计算限制值，因为不同轴的线圈参数可能不同</summary>
    partial void OnSelectedAxisChanged(Axis value) => UpdateLimits();

    /// <summary>磁场强度变化时重新计算最大频率，因为更大的磁场需要更高电压，频率上限会降低</summary>
    partial void OnMagneticFieldChanged(double value)
    {
        if (value > 0) UpdateMaxFrequency();
    }

    /// <summary>
    /// 开始输出旋转磁场。将目标磁场换算为两个正交通道的电压幅值，
    /// 然后通过协议服务下发旋转磁场指令（包含频率、幅值、相位差）。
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

        // 获取旋转轴对应的两个正交通道参数
        var (deviceA, powerA, deviceB, powerB) = GetAxisPair();
        // 两通道分别换算电压（参数可能不同，所以分别计算）
        var resultA = CalculateAxis(Axis.X, MagneticField, deviceA, powerA, Frequency);
        var resultB = CalculateAxis(Axis.X, MagneticField, deviceB, powerB, Frequency);
        if (!ValidateCalculationOrWarn(resultA, resultB)) return;

        await RunOutputAsync(
            "旋转运动",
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

    /// <summary>
    /// 切换旋转方向。正向与反向的区别在于两通道相位差为 +90° 或 -90°。
    /// </summary>
    [RelayCommand]
    private void ToggleDirection()
    {
        Direction = Direction == RotationDirection.Forward ? RotationDirection.Reverse : RotationDirection.Forward;
    }

    /// <summary>根据当前选定轴更新磁场上限和频率上限</summary>
    private void UpdateLimits()
    {
        var (deviceA, _, deviceB, _) = GetAxisPair();
        MaxMagneticField = GetMaxMagneticField(deviceA, deviceB);
        UpdateMaxFrequency();
    }

    /// <summary>
    /// 根据当前磁场强度计算最大允许频率。
    /// 取两个正交通道中较小的最大频率，因为两通道必须同时工作在允许范围内。
    /// </summary>
    private void UpdateMaxFrequency()
    {
        if (MagneticField <= 0) { MaxFrequency = 1000; return; }
        var (deviceA, powerA, deviceB, powerB) = GetAxisPair();
        MaxFrequency = Math.Min(
            GetMaxFrequency(MagneticField, deviceA, powerA),
            GetMaxFrequency(MagneticField, deviceB, powerB));
    }

    /// <summary>
    /// 根据选定的旋转轴返回正交平面内两个通道的参数。
    /// 旋转轴 X → 在 YZ 平面旋转，使用 Y 和 Z 通道；
    /// 旋转轴 Y → 在 XZ 平面旋转，使用 X 和 Z 通道；
    /// 旋转轴 Z → 在 XY 平面旋转，使用 X 和 Y 通道。
    /// </summary>
    private (AxisParameters, PowerAxisParameters, AxisParameters, PowerAxisParameters) GetAxisPair()
    {
        return SelectedAxis switch
        {
            Axis.X => (Settings.Device.Y, Settings.Power.Y, Settings.Device.Z, Settings.Power.Z),
            Axis.Y => (Settings.Device.X, Settings.Power.X, Settings.Device.Z, Settings.Power.Z),
            Axis.Z => (Settings.Device.X, Settings.Power.X, Settings.Device.Y, Settings.Power.Y),
            _ => (Settings.Device.Y, Settings.Power.Y, Settings.Device.Z, Settings.Power.Z)
        };
    }
}
