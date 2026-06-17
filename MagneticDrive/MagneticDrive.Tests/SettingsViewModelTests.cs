using FluentAssertions;
using MagneticDrive.Models;
using MagneticDrive.Services;
using MagneticDrive.ViewModels;
using Moq;

namespace MagneticDrive.Tests;

public class SettingsViewModelTests
{
    [Fact]
    public void Save_UpdatesSharedRuntimeSettingsImmediately()
    {
        var loaded = new SystemSettings();
        var runtime = new SystemSettings();
        var config = new Mock<IConfigurationService>();
        config.Setup(c => c.Load()).Returns(loaded);

        var vm = new SettingsViewModel(config.Object, runtime)
        {
            PortName = "COM10",
            BaudRate = 115200,
            DataBits = 8,
            StopBits = 1,
            Parity = "None",
            CoilConstantX = 2.5,
            ResistanceX = 1.5,
            InductanceX = 5.0,
            MaxCurrentX = 4.0,
            IndL10HzX = 5.1
        };

        vm.SaveCommand.Execute(null);

        runtime.Communication.PortName.Should().Be("COM10");
        runtime.Device.X.CoilConstant.Should().Be(2.5);
        runtime.Device.X.InductanceTable.Should().ContainSingle(p => p.Frequency == 10 && p.Inductance == 5.1);
        config.Verify(c => c.Save(It.IsAny<SystemSettings>()), Times.Once);
    }
}
