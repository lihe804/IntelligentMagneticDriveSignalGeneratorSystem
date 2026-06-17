using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using MagneticDrive.Models;
using MagneticDrive.Services;
using MagneticDrive.ViewModels;
using Moq;

namespace MagneticDrive.Tests;

public class ViewModelSafetyTests
{
    [Theory]
    [InlineData(Axis.X, Axis.Y)]
    [InlineData(Axis.Y, Axis.X)]
    [InlineData(Axis.Z, Axis.Z)]
    public async Task Rolling_StartOutput_MapsRollingAxisToExpectedProtocolAxis(Axis selectedAxis, Axis expectedProtocolAxis)
    {
        var protocol = new Mock<IScpiProtocolService>();
        var vm = new RollingViewModel(Mock.Of<ISerialPortService>(), protocol.Object, CreateSettings())
        {
            IsConnected = true,
            SelectedAxis = selectedAxis,
            MagneticField = 1,
            Frequency = 1
        };

        await vm.StartOutputCommand.ExecuteAsync(null);

        protocol.Verify(p => p.SetRotation(
            expectedProtocolAxis,
            RotationDirection.Forward,
            1,
            It.IsAny<double>(),
            It.IsAny<double>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Directional_ValidateInput_RejectsNegativeFieldBeyondLimit()
    {
        var vm = new TestDirectionalViewModel(Mock.Of<ISerialPortService>(), Mock.Of<IScpiProtocolService>(), CreateSettings())
        {
            IsConnected = true,
            MagneticFieldX = -11
        };

        var result = vm.ValidateForTest();

        result.Valid.Should().BeFalse();
        result.Message.Should().Contain("X");
    }

    [Fact]
    public void ConicalSwing_ValidateInput_RejectsNegativeOffsetBeyondLimit()
    {
        var vm = new TestConicalSwingViewModel(Mock.Of<ISerialPortService>(), Mock.Of<IScpiProtocolService>(), CreateSettings())
        {
            IsConnected = true,
            SelectedAxis = Axis.X,
            MagneticField = 1,
            Frequency = 1,
            OffsetField = -11
        };

        var result = vm.ValidateForTest();

        result.Valid.Should().BeFalse();
        result.Message.Should().Contain("偏置");
    }

    private static SystemSettings CreateSettings()
    {
        static AxisParameters Axis() => new()
        {
            CoilConstant = 1,
            Resistance = 1,
            Inductance = 0,
            MaxCurrent = 10
        };

        static PowerAxisParameters Power() => new()
        {
            MaxOutputCurrent = 10,
            MaxOutputVoltage = 100,
            Gain = 1,
            OutputResistance = 0
        };

        return new SystemSettings
        {
            Device = new DeviceParameters { X = Axis(), Y = Axis(), Z = Axis() },
            Power = new PowerParameters { X = Power(), Y = Power(), Z = Power() }
        };
    }

    private sealed class TestDirectionalViewModel : DirectionalViewModel
    {
        public TestDirectionalViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings)
            : base(serialPort, protocol, settings)
        {
        }

        public (bool Valid, string? Message) ValidateForTest() => ValidateInput();
    }

    private sealed class TestConicalSwingViewModel : ConicalSwingViewModel
    {
        public TestConicalSwingViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings)
            : base(serialPort, protocol, settings)
        {
        }

        public (bool Valid, string? Message) ValidateForTest() => ValidateInput();
    }
}
