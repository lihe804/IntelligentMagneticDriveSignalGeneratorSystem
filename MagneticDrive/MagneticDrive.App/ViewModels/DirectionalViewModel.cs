using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 定向对齐运动模式 ViewModel。
/// 物理原理：三通道同时输出直流（恒定偏置）磁场，在三维空间中合成任意方向的恒定磁场矢量。
/// 通过分别设置 X/Y/Z 三轴的磁场分量，可以精确控制合成磁场的方向和大小，
/// 使磁性粒子沿指定方向对齐排列。适用于静态定向实验。
/// </summary>
public partial class DirectionalViewModel : MotionModeViewModel
{
    /// <summary>X 轴方向的目标磁场分量 (mT)</summary>
    [ObservableProperty] private double _magneticFieldX;

    /// <summary>Y 轴方向的目标磁场分量 (mT)</summary>
    [ObservableProperty] private double _magneticFieldY;

    /// <summary>Z 轴方向的目标磁场分量 (mT)</summary>
    [ObservableProperty] private double _magneticFieldZ;

    /// <summary>X 轴允许的最大磁场强度，由线圈常数 x 最大电流决定</summary>
    public double MaxFieldX => Settings.Device.X.CoilConstant * Settings.Device.X.MaxCurrent;

    /// <summary>Y 轴允许的最大磁场强度</summary>
    public double MaxFieldY => Settings.Device.Y.CoilConstant * Settings.Device.Y.MaxCurrent;

    /// <summary>Z 轴允许的最大磁场强度</summary>
    public double MaxFieldZ => Settings.Device.Z.CoilConstant * Settings.Device.Z.MaxCurrent;

    public DirectionalViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings, DeviceSessionService? session = null)
        : base(serialPort, protocol, settings, session) { }

    /// <summary>
    /// 开始输出定向对齐磁场。三通道均使用极低频率（0.001Hz）近似直流输出，
    /// 因为定向对齐不需要交变磁场，只需恒定方向的静态磁场。
    /// </summary>
    protected override (bool Valid, string? Message) ValidateInput()
    {
        var baseResult = base.ValidateInput();
        if (!baseResult.Valid) return baseResult;

        if (Math.Abs(MagneticFieldX) > MaxFieldX) return (false, $"X 轴磁场超出安全范围（最大 ±{MaxFieldX:F3} mT），请降低后重试。");
        if (Math.Abs(MagneticFieldY) > MaxFieldY) return (false, $"Y 轴磁场超出安全范围（最大 ±{MaxFieldY:F3} mT），请降低后重试。");
        if (Math.Abs(MagneticFieldZ) > MaxFieldZ) return (false, $"Z 轴磁场超出安全范围（最大 ±{MaxFieldZ:F3} mT），请降低后重试。");

        return (true, null);
    }

    [RelayCommand]
    private async Task StartOutputAsync()
    {
        if (!CheckValidOrWarn()) return;

        // 直流模式：电感不参与稳态阻抗，使用直流公式 Vdc = B × R_total / (k × G)
        double offsetX = CalculateDcVoltage(MagneticFieldX, Settings.Device.X, Settings.Power.X);
        double offsetY = CalculateDcVoltage(MagneticFieldY, Settings.Device.Y, Settings.Power.Y);
        double offsetZ = CalculateDcVoltage(MagneticFieldZ, Settings.Device.Z, Settings.Power.Z);

        await RunOutputAsync(
            "定向对齐",
            ct => Protocol.SetDirectional(offsetX, offsetY, offsetZ, ct),
            () => SetActiveChannels(1, 2, 3));
    }
}
