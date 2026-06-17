using MagneticDrive.Models;

namespace MagneticDrive.Services;

/// <summary>
/// 系统配置服务接口。
/// 负责 SystemSettings 与 settings.xml 文件之间的序列化/反序列化。
/// </summary>
public interface IConfigurationService
{
    SystemSettings Load();
    void Save(SystemSettings settings);
}
