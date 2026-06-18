using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using MagneticDrive.Models;
using MagneticDrive.Services;
using MagneticDrive.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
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
        var serialPort = Mock.Of<ISerialPortService>();
        var settings = CreateSettings();
        var vm = new RollingViewModel(serialPort, protocol.Object, settings, CreateConnectedSession(serialPort, protocol.Object, settings))
        {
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
            It.IsAny<double>(),
            It.IsAny<double>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Rotation_StartOutput_PassesCalculatedElectricalPhaseAngles()
    {
        var protocol = new Mock<IScpiProtocolService>();
        var settings = CreateSettings();
        settings.Device.Y.Resistance = 11.41;
        settings.Device.Y.Inductance = 0.4;
        settings.Power.Y.OutputResistance = 25;
        settings.Device.Z.Resistance = 51.34;
        settings.Device.Z.Inductance = 0.51;
        settings.Power.Z.OutputResistance = 0;
        var serialPort = Mock.Of<ISerialPortService>();
        var vm = new RotationViewModel(serialPort, protocol.Object, settings, CreateConnectedSession(serialPort, protocol.Object, settings))
        {
            SelectedAxis = Axis.X,
            MagneticField = 0.1,
            Frequency = 10
        };

        await vm.StartOutputCommand.ExecuteAsync(null);

        protocol.Verify(p => p.SetRotation(
            Axis.X,
            RotationDirection.Forward,
            10,
            It.IsAny<double>(),
            It.IsAny<double>(),
            It.Is<double>(phase => Math.Abs(phase - 34.616165676) < 0.0001),
            It.Is<double>(phase => Math.Abs(phase - 31.970657044) < 0.0001),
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

    [Fact]
    public void ConicalSwing_MaxOffsetField_UsesSelectedOffsetAxisLimit()
    {
        var settings = CreateSettings();
        settings.Device.X.CoilConstant = 2;
        settings.Device.X.MaxCurrent = 3;
        settings.Device.Y.CoilConstant = 4;
        settings.Device.Y.MaxCurrent = 5;
        settings.Device.Z.CoilConstant = 6;
        settings.Device.Z.MaxCurrent = 7;
        var vm = new TestConicalSwingViewModel(Mock.Of<ISerialPortService>(), Mock.Of<IScpiProtocolService>(), settings);

        vm.SelectedAxis = Axis.X;
        vm.MaxOffsetField.Should().Be(6);

        vm.SelectedAxis = Axis.Y;
        vm.MaxOffsetField.Should().Be(20);

        vm.SelectedAxis = Axis.Z;
        vm.MaxOffsetField.Should().Be(42);
    }

    [Fact]
    public async Task Readback_IncludesVppUsingChannelGain()
    {
        var protocol = new Mock<IScpiProtocolService>();
        protocol
            .Setup(p => p.ReadChannelAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChannelReadback
            {
                Frequency = "1",
                Amplitude = "2.500",
                Offset = "0",
                Waveform = "0",
                Phase = "90",
                OutputState = "ON"
            });
        var settings = CreateSettings();
        settings.Power.Y.Gain = 20;
        var serialPort = Mock.Of<ISerialPortService>();
        var vm = new TestShakingSwingViewModel(serialPort, protocol.Object, settings, CreateConnectedSession(serialPort, protocol.Object, settings));

        await vm.ReadbackForTest("2");

        vm.ReadbackStatus.Should().Contain("Y轴 CH2");
        vm.ReadbackStatus.Should().Contain("Vpp=50.000Vpp");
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

    private static DeviceSessionService CreateConnectedSession(
        ISerialPortService serialPort,
        IScpiProtocolService protocol,
        SystemSettings settings)
    {
        return new DeviceSessionService(serialPort, protocol, settings, NullLogger<DeviceSessionService>.Instance)
        {
            IsConnected = true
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

    private sealed class TestShakingSwingViewModel : ShakingSwingViewModel
    {
        public TestShakingSwingViewModel(ISerialPortService serialPort, IScpiProtocolService protocol, SystemSettings settings, DeviceSessionService session)
            : base(serialPort, protocol, settings, session)
        {
        }

        public Task ReadbackForTest(string channel) => ReadbackAsync(channel);
    }
}
