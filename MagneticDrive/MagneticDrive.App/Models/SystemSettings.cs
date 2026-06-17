namespace MagneticDrive.Models;

/// <summary>
/// 系统全局配置的聚合根，对应 settings.xml 文件的完整内容。
/// </summary>
public class SystemSettings
{
    public DeviceParameters Device { get; set; } = new();
    public PowerParameters Power { get; set; } = new();
    public CommunicationParameters Communication { get; set; } = new();

    /// <summary>UI 刷新频率 (Hz)</summary>
    public double RefreshFrequency { get; set; } = 1.0;
}
