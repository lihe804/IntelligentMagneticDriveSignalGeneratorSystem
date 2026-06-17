namespace MagneticDrive.Models;

/// <summary>
/// 软件授权信息模型。
/// </summary>
public sealed class LicenseInfo
{
    /// <summary>是否已激活</summary>
    public bool IsActivated { get; set; }

    /// <summary>本机机器码（基于硬件信息生成）</summary>
    public string MachineCode { get; set; } = "";

    /// <summary>激活码（由厂家根据机器码签发）</summary>
    public string ActivationKey { get; set; } = "";

    /// <summary>激活时间</summary>
    public DateTime? ActivatedAt { get; set; }
}
