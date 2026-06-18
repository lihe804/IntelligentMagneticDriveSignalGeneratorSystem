namespace MagneticDrive.Models;

/// <summary>
/// 亥姆霍兹线圈装置的物理参数集合。
/// 系统通过三轴亥姆霍兹线圈产生空间磁场，每个轴的线圈具有独立的电气特性，
/// 这些参数直接决定了磁场-电压换算公式中的系数，是物理计算层的核心输入。
/// </summary>
public class DeviceParameters
{
    /// <summary>X轴（通道1）亥姆霍兹线圈参数</summary>
    public AxisParameters X { get; set; } = NewAxis(21.22, 11.41, 0.40, 1.0, 0.40, 0.28, 0.24, 0.22);

    /// <summary>Y轴（通道2）亥姆霍兹线圈参数</summary>
    public AxisParameters Y { get; set; } = NewAxis(21.22, 11.41, 0.40, 1.0, 0.40, 0.28, 0.24, 0.22);

    /// <summary>Z轴（通道3）亥姆霍兹线圈参数</summary>
    public AxisParameters Z { get; set; } = NewAxis(22.46, 51.34, 0.51, 1.0, 0.51, 0.34, 0.30, 0.28);

    private static AxisParameters NewAxis(
        double coilConstant,
        double resistance,
        double inductance,
        double maxCurrent,
        double l10,
        double l20,
        double l30,
        double l40)
    {
        return new AxisParameters
        {
            CoilConstant = coilConstant,
            Resistance = resistance,
            Inductance = inductance,
            MaxCurrent = maxCurrent,
            InductanceTable =
            [
                new() { Frequency = 10, Inductance = l10 },
                new() { Frequency = 20, Inductance = l20 },
                new() { Frequency = 30, Inductance = l30 },
                new() { Frequency = 40, Inductance = l40 }
            ]
        };
    }
}
