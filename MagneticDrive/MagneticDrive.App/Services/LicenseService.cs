using System.IO;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MagneticDrive.Models;

namespace MagneticDrive.Services;

/// <summary>
/// 软件授权服务：机器码生成、激活验证、授权文件持久化。
/// 机器码基于 CPU 序列号和网卡 MAC 地址的 SHA256 哈希。
/// </summary>
public sealed class LicenseService
{
    private readonly string _licensePath;
    private const string SecretSalt = "MagneticDrive.FY8300.2026";
    private const string LicenseFileName = "license.dat";
    private const int ActivationKeyLength = 16;

    public LicenseService(string basePath, bool useSystemLicenseLocation = true)
    {
        var licenseDirectory = useSystemLicenseLocation
            ? GetSystemLicenseDirectory()
            : basePath;
        _licensePath = Path.Combine(licenseDirectory, LicenseFileName);
    }

    private static string GetSystemLicenseDirectory()
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        return Path.Combine(programData, "IntelligentMagneticDriveSignalGeneratorSystem");
    }

    /// <summary>生成当前机器的唯一机器码（16 位十六进制）。</summary>
    public string GenerateMachineCode()
    {
        var hardwareInfo = new StringBuilder();
        hardwareInfo.Append(Environment.MachineName);
        hardwareInfo.Append('|');
        hardwareInfo.Append(Environment.ProcessorCount);
        hardwareInfo.Append('|');
        hardwareInfo.Append(Environment.OSVersion);

        try
        {
            var adapters = NetworkInterface.GetAllNetworkInterfaces();
            var mac = adapters.FirstOrDefault(a => a.GetPhysicalAddress().GetAddressBytes().Length > 0);
            if (mac != null) hardwareInfo.Append(mac.GetPhysicalAddress().ToString());
        }
        catch { }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(hardwareInfo.ToString()));
        return Convert.ToHexString(hash)[..16];
    }

    public static string NormalizeMachineCode(string? machineCode)
    {
        return (machineCode ?? "")
            .Trim()
            .Replace("-", "", StringComparison.Ordinal)
            .Replace(" ", "", StringComparison.Ordinal)
            .ToUpperInvariant();
    }

    /// <summary>根据机器码生成正式版激活码（仅供厂家使用）。</summary>
    public static string GenerateActivationKey(string machineCode)
    {
        var input = NormalizeMachineCode(machineCode) + SecretSalt;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash)[..ActivationKeyLength];
    }

    /// <summary>验证激活码是否与机器码匹配。</summary>
    public bool ValidateKey(string machineCode, string activationKey)
    {
        var normalizedKey = (activationKey ?? "").Trim().Replace("-", "", StringComparison.Ordinal).ToUpperInvariant();
        if (normalizedKey.Length != ActivationKeyLength || !normalizedKey.All(char.IsAsciiHexDigit))
            return false;

        var expected = GenerateActivationKey(machineCode);
        return string.Equals(expected, normalizedKey, StringComparison.OrdinalIgnoreCase);
    }

    public bool IsLicenseValid(LicenseInfo info, out string statusMessage)
    {
        statusMessage = "";
        var currentMachineCode = GenerateMachineCode();
        if (!info.IsActivated)
        {
            statusMessage = "软件未激活，请输入厂家提供的正式版激活码。";
            return false;
        }

        if (!string.Equals(info.MachineCode, currentMachineCode, StringComparison.OrdinalIgnoreCase))
        {
            statusMessage = "授权文件不属于当前设备，请重新激活。";
            return false;
        }

        if (!ValidateKey(currentMachineCode, info.ActivationKey))
        {
            statusMessage = "激活码无效，请重新获取激活码。";
            return false;
        }
        return true;
    }

    /// <summary>加载授权文件。</summary>
    public LicenseInfo Load()
    {
        if (!File.Exists(_licensePath))
            return new LicenseInfo { MachineCode = GenerateMachineCode() };

        try
        {
            var json = File.ReadAllText(_licensePath);
            var info = JsonSerializer.Deserialize<LicenseInfo>(json) ?? new LicenseInfo();
            if (string.IsNullOrWhiteSpace(info.MachineCode))
                info.MachineCode = GenerateMachineCode();

            return info;
        }
        catch
        {
            return new LicenseInfo { MachineCode = GenerateMachineCode() };
        }
    }

    /// <summary>保存授权文件。</summary>
    public void Save(LicenseInfo info)
    {
        var directory = Path.GetDirectoryName(_licensePath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        var json = JsonSerializer.Serialize(info);
        File.WriteAllText(_licensePath, json);
    }
}
