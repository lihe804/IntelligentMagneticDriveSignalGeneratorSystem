namespace MagneticDrive.Models;

/// <summary>
/// 单轴亥姆霍兹线圈的电气参数。
/// 这些参数由线圈的物理结构决定，在系统参数设置界面由用户输入并持久化到 settings.xml。
/// 物理计算层使用这些参数将目标磁场强度换算为信号发生器需要输出的电压值。
/// </summary>
public class AxisParameters
{
    /// <summary>
    /// 线圈常数 (mT/A)。
    /// 表示单位电流产生的磁场强度，由线圈匝数、半径等几何参数决定。
    /// 用于磁场到电流的换算：I = B / CoilConstant
    /// </summary>
    public double CoilConstant { get; set; }

    /// <summary>
    /// 线圈直流阻抗 (Ω)。
    /// 线圈绕组的纯电阻分量，影响直流工况下的电压需求。
    /// </summary>
    public double Resistance { get; set; }

    /// <summary>
    /// 线圈电感 (H)。
    /// 线圈的感抗分量，在交流工况下与频率共同决定阻抗大小，
    /// 频率越高所需驱动电压越大，因此电感值直接限制了系统的最大工作频率。
    /// </summary>
    public double Inductance { get; set; }

    /// <summary>
    /// 线圈允许的最大电流 (A)。
    /// 超过此值可能导致线圈过热或磁场饱和，用于安全校验。
    /// </summary>
    public double MaxCurrent { get; set; }

    // ── 动态电感补偿 ──

    /// <summary>
    /// 电感-频率补偿表。按频率升序排列的数据点，用于线性插值获取任意频率下的实际电感。
    /// 为空或 null 时回退到固定 <see cref="Inductance"/> 值，保持向后兼容。
    /// </summary>
    public List<InductancePoint> InductanceTable { get; set; } = new();

    /// <summary>
    /// 获取指定频率下的实际电感值 (H)。
    /// 若补偿表为空，返回固定 <see cref="Inductance"/> 值；
    /// 若频率在表范围内，通过相邻数据点线性插值；
    /// 若频率超出表范围，钳位到边界值。
    /// </summary>
    /// <param name="frequency">当前工作频率 (Hz)</param>
    /// <returns>该频率下的电感值 (H)</returns>
    public double GetInductanceAt(double frequency)
    {
        var table = InductanceTable;
        if (table is null || table.Count == 0)
            return Inductance;

        var ordered = table.OrderBy(p => p.Frequency).ToList();

        // 频率 ≤ 第一个点 → 返回首点电感
        if (frequency <= ordered[0].Frequency)
            return ordered[0].Inductance;

        // 频率 ≥ 最后一个点 → 返回末点电感
        if (frequency >= ordered[^1].Frequency)
            return ordered[^1].Inductance;

        // 二分查找区间，线性插值
        for (int i = 0; i < ordered.Count - 1; i++)
        {
            if (frequency >= ordered[i].Frequency && frequency <= ordered[i + 1].Frequency)
            {
                double t = (frequency - ordered[i].Frequency) / (ordered[i + 1].Frequency - ordered[i].Frequency);
                return ordered[i].Inductance + t * (ordered[i + 1].Inductance - ordered[i].Inductance);
            }
        }

        return Inductance;
    }

    public double GetMinimumInductance()
    {
        if (InductanceTable is { Count: > 0 })
            return InductanceTable.Where(p => p.Inductance > 0).Select(p => p.Inductance).DefaultIfEmpty(Inductance).Min();

        return Inductance;
    }

}
