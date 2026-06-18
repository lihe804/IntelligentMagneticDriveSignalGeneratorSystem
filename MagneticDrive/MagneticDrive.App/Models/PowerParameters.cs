namespace MagneticDrive.Models;

/// <summary>
/// 功率放大器参数集合。
/// 三轴各配备独立功放，参数可能不同。
/// </summary>
public class PowerParameters
{
    public PowerAxisParameters X { get; set; } = new()
    {
        MaxOutputCurrent = 1.0,
        MaxOutputVoltage = 200.0,
        Gain = 20.0,
        OutputResistance = 25.0
    };

    public PowerAxisParameters Y { get; set; } = new()
    {
        MaxOutputCurrent = 1.0,
        MaxOutputVoltage = 200.0,
        Gain = 20.0,
        OutputResistance = 25.0
    };

    public PowerAxisParameters Z { get; set; } = new()
    {
        MaxOutputCurrent = 1.0,
        MaxOutputVoltage = 200.0,
        Gain = 20.0,
        OutputResistance = 0.0
    };
}
