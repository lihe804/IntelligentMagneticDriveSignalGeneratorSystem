using System.Globalization;

namespace MagneticDrive.Services;

/// <summary>
/// FY8300 系列信号发生器 SCPI 命令构建器。纯函数，不涉及 IO。
///
/// 通道前缀规则：CH1=WM*, CH2=WF*, CH3=TF*
/// 波形代码参考 FY8300 协议 Rev1.2 第 6-7 页（CH1）/ 第 13-14 页（CH2）/ 第 20 页（CH3）
/// </summary>
public static class ScpiCommandBuilder
{
    // ── 波形代码常量 ──
    // 注意：FY8300 三个通道的波形代码映射不同！参见协议文档各通道说明。
    // CH1: 0=正弦, 5=可调脉冲, 6=直流
    // CH2: 0=正弦, 5=直流, 6=三角
    // CH3: 0=正弦, 5=可调脉冲, 6=直流

    public const int WaveformSine = 0;
    public const int WaveformDcOffset = 5; // CH2:直流波 / CH1,CH3:可调脉冲波
    public const int WaveformDc = 6;       // CH1,CH3:直流波 / CH2:三角波

    /// <summary>
    /// 生成频率设置命令。
    /// 设备实测按 Hz 数值解释数据实体；整数部分不足 9 位前补零。
    /// 例如 10 Hz 应发送 000000010，设备屏幕显示 0.010 kHz。
    /// </summary>
    public static string SetFrequency(int channel, double frequencyHz)
    {
        if (frequencyHz < 0 || frequencyHz >= 1_000_000_000)
            throw new ArgumentOutOfRangeException(nameof(frequencyHz), "频率超出范围 (0 ~ 999999999.999 Hz)");

        string prefix = channel switch
        {
            1 => "WMF",
            2 => "WFF",
            3 => "TFF",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };

        return prefix + FormatFrequencyValue(frequencyHz);
    }

    private static string FormatFrequencyValue(double frequencyHz)
    {
        var rounded = Math.Round(frequencyHz, 9, MidpointRounding.AwayFromZero);
        var text = rounded.ToString("0.#########", CultureInfo.InvariantCulture);
        var parts = text.Split('.');
        var integerPart = parts[0].PadLeft(9, '0');
        return parts.Length == 1 ? integerPart : integerPart + "." + parts[1];
    }

    /// <summary>生成幅值设置命令。幅值以伏特为单位，保留 3 位小数。</summary>
    public static string SetAmplitude(int channel, double amplitudeV)
    {
        string prefix = channel switch
        {
            1 => "WMA",
            2 => "WFA",
            3 => "TFA",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
        return prefix + amplitudeV.ToString("F3", CultureInfo.InvariantCulture);
    }

    /// <summary>生成偏置电压设置命令。空格分隔（协议要求）。</summary>
    public static string SetOffset(int channel, double offsetV)
    {
        string prefix = channel switch
        {
            1 => "WMO",
            2 => "WFO",
            3 => "TFO",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
        return prefix + " " + offsetV.ToString("F3", CultureInfo.InvariantCulture);
    }

    /// <summary>生成波形选择命令。</summary>
    public static string SetWaveform(int channel, int waveformCode)
    {
        string prefix = channel switch
        {
            1 => "WMW",
            2 => "WFW",
            3 => "TFW",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
        return prefix + waveformCode.ToString();
    }

    /// <summary>生成相位设置命令。协议要求以度为单位，保留 1 位小数。</summary>
    public static string SetPhase(int channel, double phaseDegrees)
    {
        string prefix = channel switch
        {
            1 => "WMP",
            2 => "WFP",
            3 => "TFP",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
        return prefix + NormalizePhase(phaseDegrees).ToString("F1", CultureInfo.InvariantCulture);
    }

    private static double NormalizePhase(double phaseDegrees)
    {
        var normalized = phaseDegrees % 360.0;
        return normalized < 0 ? normalized + 360.0 : normalized;
    }

    /// <summary>生成通道输出开关命令。1=开, 0=关。</summary>
    public static string SetOutput(int channel, bool on)
    {
        return channel switch
        {
            1 => on ? "WMN1" : "WMN0",
            2 => on ? "WFN1" : "WFN0",
            3 => on ? "TFN1" : "TFN0",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }

    /// <summary>生成读取本机型号命令。FY8300 协议 Rev1.2 第 5 页。</summary>
    public static string ReadModel() => "UMO";

    /// <summary>生成读取本机 ID 命令。FY8300 协议 Rev1.2 第 5 页。</summary>
    public static string ReadId() => "UID";

    /// <summary>生成同步类型设置命令。0~7 分别对应波形、频率、幅度、偏置、占空比、上升时间、下降时间、开关。</summary>
    public static string SetSync(int syncType, bool enabled)
    {
        if (syncType is < 0 or > 7)
            throw new ArgumentOutOfRangeException(nameof(syncType));

        return (enabled ? "USA" : "USD") + syncType.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>生成同步信息读取命令。RSA7 读取通道开关同步状态。</summary>
    public static string ReadSync(int syncType)
    {
        if (syncType is < 0 or > 7)
            throw new ArgumentOutOfRangeException(nameof(syncType));

        return "RSA" + syncType.ToString(CultureInfo.InvariantCulture);
    }

    // ── 参数回读命令（读取前缀：CH1=RM*, CH2=RF*, CH3=RT*）──

    private static string ReadPrefix(int channel, string suffix)
    {
        return channel switch
        {
            1 => "RM" + suffix,
            2 => "RF" + suffix,
            3 => "RT" + suffix,
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }

    /// <summary>读取当前频率。</summary>
    public static string ReadFrequency(int channel) => ReadPrefix(channel, "F");

    /// <summary>读取当前幅值。</summary>
    public static string ReadAmplitude(int channel) => ReadPrefix(channel, "A");

    /// <summary>读取当前偏置。</summary>
    public static string ReadOffset(int channel) => ReadPrefix(channel, "O");

    /// <summary>读取当前波形代码。</summary>
    public static string ReadWaveform(int channel) => ReadPrefix(channel, "W");

    /// <summary>读取当前相位。</summary>
    public static string ReadPhase(int channel) => ReadPrefix(channel, "P");

    /// <summary>读取输出状态。</summary>
    public static string ReadOutput(int channel) => ReadPrefix(channel, "N");
}
