namespace MagneticDrive.Models;

/// <summary>
/// 单轴功率放大器的电气参数。
/// 功放位于信号发生器和线圈之间，将小信号放大为大功率驱动信号。
/// 用于：1) 计算信号发生器需要输出的电压（反推放大倍数）；
/// 2) 校验输出是否超出功放能力范围（安全保护）。
/// </summary>
public class PowerAxisParameters
{
    /// <summary>功放最大输出电流 (A)</summary>
    public double MaxOutputCurrent { get; set; }

    /// <summary>功放最大输出电压 (V)，决定频率上限</summary>
    public double MaxOutputVoltage { get; set; }

    /// <summary>放大倍数（无量纲）</summary>
    public double Gain { get; set; }

    /// <summary>功放输出阻抗 (Ω)，与线圈阻抗共同构成负载回路总阻抗</summary>
    public double OutputResistance { get; set; }
}
