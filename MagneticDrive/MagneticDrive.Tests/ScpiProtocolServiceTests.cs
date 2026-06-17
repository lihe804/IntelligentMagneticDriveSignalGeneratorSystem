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

        await protocol.SetShakingSwing(axis, frequency: 1, amplitude: 2);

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
    }

    [Fact]
    public async Task SendOutputCommand_RetriesWhenReadbackDoesNotMatchExpectedState()
    {
        var serial = new FakeSerialPortService();
        serial.SetQueryResponses("RMN", "0", "0", "255");
        var protocol = new ScpiProtocolService(serial);

        await protocol.SetShakingSwing(Axis.X, frequency: 1, amplitude: 2);

        serial.SentCommands.Count(command => command == "WMN1").Should().Be(2);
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
