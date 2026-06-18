using FluentAssertions;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.Tests;

public class ScpiProtocolServiceTests
{
    [Theory]
    [InlineData(Axis.X, "WMN1")]
    [InlineData(Axis.Y, "WFN1")]
    [InlineData(Axis.Z, "TFN1")]
    public async Task SetShakingSwing_TurnsOnOnlySelectedChannel(Axis axis, string expectedOnCommand)
    {
        var serial = new FakeSerialPortService();
        var protocol = new ScpiProtocolService(serial);

        await protocol.SetShakingSwing(axis, frequency: 1, amplitude: 2, phase: 0);

        var outputCommands = serial.SentCommands
            .Where(IsOutputCommand)
            .ToArray();

        outputCommands.Should().Equal("WMN0", "WFN0", "TFN0", expectedOnCommand);
        outputCommands.Should().NotContain(OutputOnCommands().Except([expectedOnCommand]));
    }

    [Fact]
    public async Task TurnOffAll_TurnsOffAndVerifiesAllChannels()
    {
        var serial = new FakeSerialPortService();
        serial.SetOutputState(1, true);
        serial.SetOutputState(2, true);
        serial.SetOutputState(3, true);
        var protocol = new ScpiProtocolService(serial);

        await protocol.TurnOffAll();

        serial.SentCommands.Where(IsOutputCommand).Should().Equal("WMN0", "WFN0", "TFN0");
        serial.GetOutputState(1).Should().BeFalse();
        serial.GetOutputState(2).Should().BeFalse();
        serial.GetOutputState(3).Should().BeFalse();
        serial.Queries.Should().Contain(["RMN", "RFN", "RTN"]);
        serial.SentCommands.Should().ContainInOrder(
            "WMF000000000", "WMA0.000", "WMO 0.000", "WMP0.0",
            "WFF000000000", "WFA0.000", "WFO 0.000", "WFP0.0",
            "TFF000000000", "TFA0.000", "TFO 0.000", "TFP0.0");
    }

    [Fact]
    public async Task TurnOffAll_RetriesCh2AmplitudeResetUntilReadbackIsZero()
    {
        var serial = new FakeSerialPortService();
        serial.SetQueryResponses("RFA", "41690", "41690", "0");
        var protocol = new ScpiProtocolService(serial);

        await protocol.TurnOffAll();

        serial.SentCommands.Should().ContainInOrder("WFA0.000", "WFA0", "WFA00000");
    }

    [Fact]
    public async Task SendOutputCommand_RetriesWhenReadbackDoesNotMatchExpectedState()
    {
        var serial = new FakeSerialPortService();
        serial.SetQueryResponses("RMN", "0", "0", "255");
        var protocol = new ScpiProtocolService(serial);

        await protocol.SetShakingSwing(Axis.X, frequency: 1, amplitude: 2, phase: 0);

        serial.SentCommands.Count(command => command == "WMN1").Should().Be(2);
    }

    [Theory]
    [InlineData(RotationDirection.Forward, "WFP10.0", "TFP110.0")]
    [InlineData(RotationDirection.Reverse, "WFP100.0", "TFP20.0")]
    public async Task SetRotation_XAxis_UsesCustomerPhaseDirection(
        RotationDirection direction,
        string expectedCh2Phase,
        string expectedCh3Phase)
    {
        var serial = new FakeSerialPortService();
        var protocol = new ScpiProtocolService(serial);

        await protocol.SetRotation(Axis.X, direction, frequency: 10, amplitudeA: 1, amplitudeB: 1, phaseA: 10, phaseB: 20);

        var phaseCommands = serial.SentCommands
            .Where(command => command.StartsWith("WFP") || command.StartsWith("TFP"))
            .TakeLast(2)
            .ToArray();

        phaseCommands.Should().Equal(expectedCh2Phase, expectedCh3Phase);
    }

    [Fact]
    public async Task SetRotation_DisablesChannelSynchronizationBeforeOutput()
    {
        var serial = new FakeSerialPortService();
        var protocol = new ScpiProtocolService(serial);

        await protocol.SetRotation(Axis.X, RotationDirection.Forward, frequency: 10, amplitudeA: 1, amplitudeB: 1, phaseA: 0, phaseB: 0);

        serial.SentCommands.Should().ContainInOrder("USD0", "USD1", "USD2", "USD3", "USD7");
        serial.Queries.Count(command => command.StartsWith("RSA")).Should().Be(5);
        serial.Queries.Where(command => command.StartsWith("RSA")).Should().Equal("RSA0", "RSA1", "RSA2", "RSA3", "RSA7");
    }

    [Theory]
    [InlineData(RotationDirection.Forward, "WFP10.0", "TFP110.0")]
    [InlineData(RotationDirection.Reverse, "WFP100.0", "TFP20.0")]
    public async Task SetConicalSwing_XAxis_UsesSameCustomerPhaseDirection(
        RotationDirection direction,
        string expectedCh2Phase,
        string expectedCh3Phase)
    {
        var serial = new FakeSerialPortService();
        var protocol = new ScpiProtocolService(serial);

        await protocol.SetConicalSwing(Axis.X, direction, frequency: 10, offset: 0.1, amplitudeA: 1, amplitudeB: 1, phaseA: 10, phaseB: 20);

        var phaseCommands = serial.SentCommands
            .Where(command => command.StartsWith("WFP") || command.StartsWith("TFP"))
            .TakeLast(2)
            .ToArray();

        phaseCommands.Should().Equal(expectedCh2Phase, expectedCh3Phase);
    }

    [Theory]
    [InlineData("0", "OFF")]
    [InlineData("0000000000", "OFF")]
    [InlineData("255", "ON")]
    [InlineData("0000000255", "ON")]
    public async Task ReadChannelAsync_FormatsOutputState(string rawReadback, string expectedState)
    {
        var serial = new FakeSerialPortService();
        serial.SetQueryResponses("RMN", rawReadback);
        var protocol = new ScpiProtocolService(serial);

        var readback = await protocol.ReadChannelAsync(1);

        readback.OutputState.Should().Be(expectedState);
    }

    [Fact]
    public async Task ReadChannelAsync_FormatsDeviceEncodedReadbackValues()
    {
        var serial = new FakeSerialPortService();
        serial.SetQueryResponses("RMF", "10.000000");
        serial.SetQueryResponses("RMA", "41690");
        serial.SetQueryResponses("RMO", "0");
        serial.SetQueryResponses("RMP", "34600");
        var protocol = new ScpiProtocolService(serial);

        var readback = await protocol.ReadChannelAsync(1);

        readback.Frequency.Should().Be("0.01");
        readback.Amplitude.Should().Be("4.169");
        readback.Offset.Should().Be("0");
        readback.Phase.Should().Be("34.6");
    }

    [Fact]
    public async Task ReadChannelAsync_FormatsFrequencyReadbackAsDeviceKhz()
    {
        var serial = new FakeSerialPortService();
        serial.SetQueryResponses("RMF", "10000000.000000");
        var protocol = new ScpiProtocolService(serial);

        var readback = await protocol.ReadChannelAsync(1);

        readback.Frequency.Should().Be("10000");
    }

    [Fact]
    public async Task ReadChannelAsync_FormatsProtocolDocumentPhaseReadbackValues()
    {
        var serial = new FakeSerialPortService();
        serial.SetQueryResponses("RMP", "1289");
        var protocol = new ScpiProtocolService(serial);

        var readback = await protocol.ReadChannelAsync(1);

        readback.Phase.Should().Be("128.9");
    }

    [Fact]
    public async Task ReadChannelAsync_KeepsAlreadyFormattedDecimalReadbackValues()
    {
        var serial = new FakeSerialPortService();
        serial.SetQueryResponses("RMA", "2.887");
        serial.SetQueryResponses("RMP", "90.000");
        var protocol = new ScpiProtocolService(serial);

        var readback = await protocol.ReadChannelAsync(1);

        readback.Amplitude.Should().Be("2.887");
        readback.Phase.Should().Be("90");
    }

    private static bool IsOutputCommand(string command)
    {
        return OutputOnCommands().Contains(command)
            || command is "WMN0" or "WFN0" or "TFN0";
    }

    private static string[] OutputOnCommands()
    {
        return ["WMN1", "WFN1", "TFN1"];
    }

    private sealed class FakeSerialPortService : ISerialPortService
    {
        private readonly Dictionary<int, bool> _outputStates = new()
        {
            [1] = false,
            [2] = false,
            [3] = false,
        };

        private readonly Dictionary<string, Queue<string>> _queryResponses = new();

        public bool IsConnected => true;
        public List<string> SentCommands { get; } = [];
        public List<string> Queries { get; } = [];

        public Task ConnectAsync(CommunicationParameters parameters, CancellationToken ct = default) => Task.CompletedTask;

        public Task DisconnectAsync() => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public ValueTask SendCommandAsync(string command, CancellationToken ct = default)
        {
            SentCommands.Add(command);

            switch (command)
            {
                case "WMN0":
                    _outputStates[1] = false;
                    break;
                case "WMN1":
                    _outputStates[1] = true;
                    break;
                case "WFN0":
                    _outputStates[2] = false;
                    break;
                case "WFN1":
                    _outputStates[2] = true;
                    break;
                case "TFN0":
                    _outputStates[3] = false;
                    break;
                case "TFN1":
                    _outputStates[3] = true;
                    break;
            }

            return ValueTask.CompletedTask;
        }

        public Task<string> QueryAsync(string command, CancellationToken ct = default)
        {
            Queries.Add(command);

            if (_queryResponses.TryGetValue(command, out var responses) && responses.Count > 0)
                return Task.FromResult(responses.Dequeue());

            return Task.FromResult(command switch
            {
                "RMN" => _outputStates[1] ? "255" : "0",
                "RFN" => _outputStates[2] ? "255" : "0",
                "RTN" => _outputStates[3] ? "255" : "0",
                _ => "0"
            });
        }

        public void SetOutputState(int channel, bool on)
        {
            _outputStates[channel] = on;
        }

        public bool GetOutputState(int channel)
        {
            return _outputStates[channel];
        }

        public void SetQueryResponses(string command, params string[] responses)
        {
            _queryResponses[command] = new Queue<string>(responses);
        }
    }
}
