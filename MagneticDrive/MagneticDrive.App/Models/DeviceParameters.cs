namespace MagneticDrive.Models;

/// <summary>
/// 亥姆霍兹线圈装置的物理参数集合。
/// 系统通过三轴亥姆霍兹线圈产生空间磁场，每个轴的线圈具有独立的电气特性，
/// 这些参数直接决定了磁场-电压换算公式中的系数，是物理计算层的核心输入。
/// </summary>
public class DeviceParameters
{
    /// <summary>X轴（通道1）亥姆霍兹线圈参数</summary>
    public AxisParameters X { get; set; } = new();

    /// <summary>Y轴（通道2）亥姆霍兹线圈参数</summary>
    public AxisParameters Y { get; set; } = new();

    /// <summary>Z轴（通道3）亥姆霍兹线圈参数</summary>
    public AxisParameters Z { get; set; } = new();
}
