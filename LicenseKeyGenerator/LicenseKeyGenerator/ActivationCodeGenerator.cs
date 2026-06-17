using System.Security.Cryptography;
using System.Text;

namespace LicenseKeyGenerator;

internal static class ActivationCodeGenerator
{
    private const string SecretSalt = "MagneticDrive.FY8300.2026";
    private const int MachineCodeLength = 16;
    private const int ActivationCodeLength = 16;

    public static string NormalizeMachineCode(string? machineCode)
    {
        return (machineCode ?? "")
            .Trim()
            .Replace("-", "", StringComparison.Ordinal)
            .Replace(" ", "", StringComparison.Ordinal)
            .ToUpperInvariant();
    }

    public static bool IsValidMachineCode(string? machineCode)
    {
        string normalized = NormalizeMachineCode(machineCode);
        return normalized.Length == MachineCodeLength && normalized.All(char.IsAsciiHexDigit);
    }

    public static string Generate(string machineCode)
    {
        string normalized = NormalizeMachineCode(machineCode);
        if (!IsValidMachineCode(normalized))
            throw new ArgumentException("Machine code must be 16 hexadecimal characters.", nameof(machineCode));

        var input = normalized + SecretSalt;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash)[..ActivationCodeLength];
    }
}
