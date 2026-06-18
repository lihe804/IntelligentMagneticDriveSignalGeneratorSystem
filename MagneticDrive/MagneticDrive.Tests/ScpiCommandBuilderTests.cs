using FluentAssertions;
using MagneticDrive.Services;

namespace MagneticDrive.Tests;

public class ScpiCommandBuilderTests
{
    [Theory]
    [InlineData(1, 1.0, "WMF000000001")]
    [InlineData(2, 1.0, "WFF000000001")]
    [InlineData(3, 1.0, "TFF000000001")]
    [InlineData(1, 10.0, "WMF000000010")]
    [InlineData(1, 100.0, "WMF000000100")]
    [InlineData(1, 10.5, "WMF000000010.5")]
    [InlineData(1, 0.001, "WMF000000000.001")]
    public void SetFrequency_GeneratesCorrectCommand(int channel, double freq, string expected)
    {
        ScpiCommandBuilder.SetFrequency(channel, freq).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, 1.234, "WMA1.234")]
    [InlineData(2, 0.5, "WFA0.500")]
    [InlineData(3, 2.0, "TFA2.000")]
    public void SetAmplitude_GeneratesCorrectCommand(int channel, double amp, string expected)
    {
        ScpiCommandBuilder.SetAmplitude(channel, amp).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, 1.5, "WMO 1.500")]
    [InlineData(2, -0.5, "WFO -0.500")]
    [InlineData(3, 0.0, "TFO 0.000")]
    public void SetOffset_GeneratesCorrectCommand(int channel, double offset, string expected)
    {
        ScpiCommandBuilder.SetOffset(channel, offset).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, true, "WMN1")]
    [InlineData(1, false, "WMN0")]
    [InlineData(2, true, "WFN1")]
    [InlineData(2, false, "WFN0")]
    [InlineData(3, true, "TFN1")]
    [InlineData(3, false, "TFN0")]
    public void SetOutput_GeneratesCorrectCommand(int channel, bool on, string expected)
    {
        ScpiCommandBuilder.SetOutput(channel, on).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, "RMN")]
    [InlineData(2, "RFN")]
    [InlineData(3, "RTN")]
    public void ReadOutput_GeneratesCorrectCommand(int channel, string expected)
    {
        ScpiCommandBuilder.ReadOutput(channel).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, true, "USA0")]
    [InlineData(7, true, "USA7")]
    [InlineData(0, false, "USD0")]
    [InlineData(7, false, "USD7")]
    public void SetSync_GeneratesCorrectCommand(int syncType, bool enabled, string expected)
    {
        ScpiCommandBuilder.SetSync(syncType, enabled).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, "RSA0")]
    [InlineData(7, "RSA7")]
    public void ReadSync_GeneratesCorrectCommand(int syncType, string expected)
    {
        ScpiCommandBuilder.ReadSync(syncType).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, 0, "WMW0")]
    [InlineData(2, 5, "WFW5")]
    [InlineData(3, 6, "TFW6")]
    public void SetWaveform_GeneratesCorrectCommand(int channel, int waveform, string expected)
    {
        ScpiCommandBuilder.SetWaveform(channel, waveform).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, 90, "WMP90.0")]
    [InlineData(2, 0, "WFP0.0")]
    [InlineData(3, 180, "TFP180.0")]
    [InlineData(2, 34.616, "WFP34.6")]
    [InlineData(3, 391.97, "TFP32.0")]
    public void SetPhase_GeneratesCorrectCommand(int channel, double phase, string expected)
    {
        ScpiCommandBuilder.SetPhase(channel, phase).Should().Be(expected);
    }

    [Fact]
    public void SetFrequency_ThrowsOnOutOfRange()
    {
        var act = () => ScpiCommandBuilder.SetFrequency(1, 1_000_000_000);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SetFrequency_ThrowsOnInvalidChannel()
    {
        var act = () => ScpiCommandBuilder.SetFrequency(4, 1.0);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
