using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 正弦摆动运动模式 ViewModel。
/// 物理原理：仅使用单通道输出正弦波磁场，使磁性粒子沿选定轴方向做往复摆动。
/// 与旋转模式不同，这里不需要两通道合成旋转磁场，只需单轴交变磁场即可。
/// 适用于需要线性往复运动的实验场景。
/// </summary>
public partial class ShakingSwingViewModel : MotionModeViewModel
{
    /// <summary>摆动方向轴（单通道正弦波输出的轴向）</summary>
    [ObservableProperty] private Axis _selectedAxis = Axis.X;

    /// <summary>用户设定的目标磁场强度 (mT)</summary>
    [ObservableProperty] private double _magneticField;

    /// <summary>用户设定的摆动频率 (Hz)</summary>
    [ObservableProperty] private double _frequency;

    /// <summary>当前轴允许的最大磁场强度 (mT)，由线圈常数和最大电流决定</summary>
    [ObservableProperty] private double _maxMagneticField;

    /// <summary>当前磁场下允许的最大频率 (Hz)</summary>
    [ObservableProperty] private double _maxFrequency = 1000;

    public ShakingSwingViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings, DeviceSessionService? session = null)
        : base(serialPort, protocol, settings, session)
    {
        UpdateLimits();
    }

    partial void OnSelectedAxisChanged(Axis value) => UpdateLimits();
    partial void OnMagneticFieldChanged(double value) { if (value > 0) UpdateMaxFrequency(); }

    /// <summary>
    /// 开始输出正弦摆动磁场。单通道正弦波输出，无需相位差配合。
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

        var (device, power) = GetAxisParams();
        var result = CalculateAxis(SelectedAxis, MagneticField, device, power, Frequency);
        if (!ValidateCalculationOrWarn(result)) return;

        await RunOutputAsync(
            "正弦摆动",
            ct => Protocol.SetShakingSwing(SelectedAxis, Frequency, result.SignalGeneratorVoltageVpp, result.PhaseAngleDegree, ct),
            () => SetActiveChannelsForAxis(SelectedAxis));
    }

    private void UpdateLimits()
    {
        var (device, _) = GetAxisParams();
        // 单轴模式下最大磁场仅取决于该轴自身的线圈常数和最大电流
        MaxMagneticField = device.CoilConstant * device.MaxCurrent;
        UpdateMaxFrequency();
    }

    private void UpdateMaxFrequency()
    {
        if (MagneticField <= 0) { MaxFrequency = 1000; return; }
        var (device, power) = GetAxisParams();
        // 单通道模式只需考虑一个轴的频率限制
        MaxFrequency = GetMaxFrequency(MagneticField, device, power);
    }

    /// <summary>
    /// 获取选定轴的线圈和功放参数。
    /// 正弦摆动模式只使用单个通道，直接返回对应轴的参数即可。
    /// </summary>
    private (AxisParameters, PowerAxisParameters) GetAxisParams()
    {
        return SelectedAxis switch
        {
            Axis.X => (Settings.Device.X, Settings.Power.X),
            Axis.Y => (Settings.Device.Y, Settings.Power.Y),
            _ => (Settings.Device.Z, Settings.Power.Z)
        };
    }
}
