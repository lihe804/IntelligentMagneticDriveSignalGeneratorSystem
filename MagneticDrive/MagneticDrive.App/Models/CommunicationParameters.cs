using System.IO.Ports;

namespace MagneticDrive.Models;

/// <summary>
/// 串口通信参数配置。
/// 默认值匹配 FY8300 出厂设置：115200 波特率、8数据位、1停止位、无校验。
/// </summary>
public class CommunicationParameters
{
    public string PortName { get; set; } = "COM1";
    public int BaudRate { get; set; } = 115200;
    public int DataBits { get; set; } = 8;
    public StopBits StopBits { get; set; } = StopBits.One;
    public Parity Parity { get; set; } = Parity.None;
}
