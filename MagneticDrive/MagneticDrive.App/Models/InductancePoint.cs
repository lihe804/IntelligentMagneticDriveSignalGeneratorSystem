namespace MagneticDrive.Models;

/// <summary>
/// 电感-频率数据点，用于动态电感补偿表。
/// 线圈电感值随频率变化（集肤效应、磁芯材料特性等），通过多个数据点线性插值
/// 获得任意频率下的实际电感值，替代固定电感设定。
/// </summary>
public sealed class InductancePoint : IComparable<InductancePoint>
{
    /// <summary>频率 (Hz)</summary>
    public double Frequency { get; set; }

    /// <summary>该频率下的线圈电感 (mH)</summary>
    public double Inductance { get; set; }

    public int CompareTo(InductancePoint? other)
    {
        if (other is null) return 1;
        return Frequency.CompareTo(other.Frequency);
    }
}
