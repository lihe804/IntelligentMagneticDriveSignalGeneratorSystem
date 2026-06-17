namespace MagneticDrive.Models;

/// <summary>
/// 功率放大器参数集合。
/// 三轴各配备独立功放，参数可能不同。
/// </summary>
public class PowerParameters
{
    public PowerAxisParameters X { get; set; } = new();
    public PowerAxisParameters Y { get; set; } = new();
    public PowerAxisParameters Z { get; set; } = new();
}
