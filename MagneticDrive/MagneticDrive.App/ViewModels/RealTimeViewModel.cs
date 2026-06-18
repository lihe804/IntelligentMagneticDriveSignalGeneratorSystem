using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 实时驱动运动模式 ViewModel。
/// 提供即时交互式控制：用户可以实时点击任意轴向按钮立即切换旋转磁场方向，
/// 无需停止再重新配置。适用于需要手动操纵磁性粒子路径的实验场景。
/// 最大磁场和频率限制取所有轴中最保守的值，确保任意方向切换都安全。
/// </summary>
public partial class RealTimeViewModel : MotionModeViewModel
{
    /// <summary>用户设定的目标磁场强度 (mT)，所有方向共用同一磁场值</summary>
    [ObservableProperty] private double _magneticField;

    /// <summary>用户设定的旋转频率 (Hz)，所有方向共用同一频率</summary>
    [ObservableProperty] private double _frequency;

    /// <summary>全局最大磁场强度 (mT)，取三轴中最小值以确保任意方向都安全</summary>
    [ObservableProperty] private double _maxMagneticField;

    /// <summary>全局最大频率 (Hz)，取所有轴对中最小值</summary>
    [ObservableProperty] private double _maxFrequency = 1000;

    public RealTimeViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings, DeviceSessionService? session = null)
        : base(serialPort, protocol, settings, session)
    {
        // 取三轴中最小的最大磁场值，确保无论切换到哪个方向都不会超限
        MaxMagneticField = Math.Min(
            Math.Min(settings.Device.X.CoilConstant * settings.Device.X.MaxCurrent,
                     settings.Device.Y.CoilConstant * settings.Device.Y.MaxCurrent),
            settings.Device.Z.CoilConstant * settings.Device.Z.MaxCurrent);
    }

    partial void OnMagneticFieldChanged(double value)
    {
        if (value > 0) UpdateMaxFrequency();
    }

    /// <summary>
    /// 驱动指定轴向和方向的旋转磁场。通过字符串参数 "轴_方向" 格式传入，
    /// 支持 UI 按钮直接绑定 CommandParameter（如 "X_Forward"、"Z_Reverse"）。
    /// </summary>
    /// <param name="axisDirection">格式为 "Axis_Direction" 的字符串，如 "X_Forward"</param>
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
    private async Task DriveAxisAsync(string axisDirection)
    {
        if (!CheckValidOrWarn()) return;

        // 解析 "X_Forward" 格式的字符串为枚举值
        var parts = axisDirection.Split('_');
        var axis = Enum.Parse<Axis>(parts[0]);
        var direction = Enum.Parse<RotationDirection>(parts[1]);

        var (deviceA, powerA, deviceB, powerB) = GetAxisPair(axis);
        var resultA = CalculateAxis(Axis.X, MagneticField, deviceA, powerA, Frequency);
        var resultB = CalculateAxis(Axis.X, MagneticField, deviceB, powerB, Frequency);
        if (!ValidateCalculationOrWarn(resultA, resultB)) return;

        await RunOutputAsync(
            "实时驱动",
            ct => Protocol.SetRotation(
                axis,
                direction,
                Frequency,
                resultA.SignalGeneratorVoltageVpp,
                resultB.SignalGeneratorVoltageVpp,
                resultA.PhaseAngleDegree,
                resultB.PhaseAngleDegree,
                ct),
            () => SetActiveChannelsForRotationAxis(axis));
    }

    /// <summary>
    /// 默认启动输出（X 轴正向），供通用的"开始输出"按钮使用。
    /// </summary>
    [RelayCommand]
    private async Task StartOutputAsync()
    {
        if (!CheckValidOrWarn()) return;
        await DriveAxisAsync("X_Forward");
    }

    /// <summary>
    /// 计算全局最大频率：遍历所有三个轴对，取最小值。
    /// 因为实时模式允许随时切换方向，必须确保所有方向都在安全范围内。
    /// </summary>
    private void UpdateMaxFrequency()
    {
        if (MagneticField <= 0) { MaxFrequency = 1000; return; }
        double min = double.MaxValue;
        foreach (var axis in new[] { Axis.X, Axis.Y, Axis.Z })
        {
            var (dA, pA, dB, pB) = GetAxisPair(axis);
            min = Math.Min(min, Math.Min(
                GetMaxFrequency(MagneticField, dA, pA),
                GetMaxFrequency(MagneticField, dB, pB)));
        }
        MaxFrequency = min;
    }

    /// <summary>
    /// 获取指定旋转轴的正交通道对参数。映射逻辑与 RotationViewModel 相同。
    /// </summary>
    private (AxisParameters, PowerAxisParameters, AxisParameters, PowerAxisParameters) GetAxisPair(Axis axis)
    {
        return axis switch
        {
            Axis.X => (Settings.Device.Y, Settings.Power.Y, Settings.Device.Z, Settings.Power.Z),
            Axis.Y => (Settings.Device.X, Settings.Power.X, Settings.Device.Z, Settings.Power.Z),
            _ => (Settings.Device.X, Settings.Power.X, Settings.Device.Y, Settings.Power.Y)
        };
    }
}
