using FluentAssertions;
using MagneticDrive.Services;

namespace MagneticDrive.Tests;

public class LicenseServiceTests
{
    [Fact]
    public void FullActivationCycle_GenerateThenValidate_Success()
    {
        var service = new LicenseService(AppDomain.CurrentDomain.BaseDirectory);
        var machineCode = service.GenerateMachineCode();

        machineCode.Should().NotBeNullOrEmpty();
        machineCode.Should().HaveLength(16);

        var activationKey = LicenseService.GenerateActivationKey(machineCode);
        activationKey.Should().NotBeNullOrEmpty();
        activationKey.Should().HaveLength(16);
        activationKey.Should().NotBe(machineCode);

        service.ValidateKey(machineCode, activationKey).Should().BeTrue();
        service.ValidateKey(machineCode, "0000000000000000").Should().BeFalse();
        service.ValidateKey("0000000000000000", activationKey).Should().BeFalse();
    }

    [Fact]
    public void GenerateActivationKey_ForThisMachine_PrintsToOutput()
    {
        var service = new LicenseService(AppDomain.CurrentDomain.BaseDirectory);
        var machineCode = service.GenerateMachineCode();
        var activationKey = LicenseService.GenerateActivationKey(machineCode);

        Console.WriteLine("====================================");
        Console.WriteLine($"  Machine Code  : {machineCode}");
        Console.WriteLine($"  Activation Key: {activationKey}");
        Console.WriteLine("====================================");

        service.ValidateKey(machineCode, activationKey).Should().BeTrue();
    }

    [Fact]
    public void IsLicenseValid_WhenActivatedWithMatchingPermanentKey_ReturnsTrue()
    {
        var service = new LicenseService(AppDomain.CurrentDomain.BaseDirectory);
        var machineCode = service.GenerateMachineCode();
        var activationKey = LicenseService.GenerateActivationKey(machineCode);

        var info = new Models.LicenseInfo
        {
            IsActivated = true,
            MachineCode = machineCode,
            ActivationKey = activationKey,
            ActivatedAt = DateTime.Now
        };

        service.IsLicenseValid(info, out var statusMessage).Should().BeTrue();
        statusMessage.Should().BeEmpty();
    }

    [Fact]
    public void GenerateKey_ForGivenMachineCode_PrintsToOutput()
    {
        var machineCode = "C0A8F3E1B2D4C5A6";
        var activationKey = LicenseService.GenerateActivationKey(machineCode);

        Console.WriteLine($"Machine Code  : {machineCode}");
        Console.WriteLine($"Activation Key: {activationKey}");

        activationKey.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void SaveAndLoad_LocalLicenseFile_RoundtripOk()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), "MagneticDrive.Tests", Guid.NewGuid().ToString("N"));
        var service = new LicenseService(testDirectory, useSystemLicenseLocation: false);
        var machineCode = service.GenerateMachineCode();
        var activationKey = LicenseService.GenerateActivationKey(machineCode);

        try
        {
            service.Save(new Models.LicenseInfo
            {
                IsActivated = true,
                MachineCode = machineCode,
                ActivationKey = activationKey,
                ActivatedAt = DateTime.Now
            });

            var loaded = service.Load();
            loaded.IsActivated.Should().BeTrue();
            loaded.MachineCode.Should().Be(machineCode);
            loaded.ActivationKey.Should().Be(activationKey);
        }
        finally
        {
            if (Directory.Exists(testDirectory))
                Directory.Delete(testDirectory, recursive: true);
        }
    }
}
