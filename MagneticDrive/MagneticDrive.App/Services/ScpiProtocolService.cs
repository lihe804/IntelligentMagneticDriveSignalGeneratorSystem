using MagneticDrive.Models;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MagneticDrive.Services;

/// <summary>
/// SCPI 协议编排服务实现。
/// 将运动模式的物理语义转换为按正确顺序发送的 SCPI 命令序列。
///
/// 命令发送顺序：
/// 1. TurnOffAll — 安全，避免切换模式时产生瞬态异常波形
/// 2. SetWaveform — 设置各通道波形类型
/// 3. SetFrequency + SetAmplitude — 设置频率和幅值
/// 4. SetPhase — 设置相位关系（旋转模式）
/// 5. SetOutput(true) — 参数就绪后再开启输出
///
/// 通道 ↔ 轴映射：CH1(WM*)=X, CH2(WF*)=Y, CH3(TF*)=Z
/// </summary>
public sealed class ScpiProtocolService : IScpiProtocolService
{
    private const int OutputVerificationAttempts = 3;
    private const int OutputReadbackDelayMs = 80;
    private const int ParameterResetAttempts = 3;
    private const int ParameterResetReadbackDelayMs = 80;

    private readonly ISerialPortService _serial;
    private readonly ILogger<ScpiProtocolService> _logger;
    private readonly SemaphoreSlim _sequenceLock = new(1, 1);
    private readonly bool[] _commandedOutputStates = new bool[4];

    public ScpiProtocolService(ISerialPortService serial, ILogger<ScpiProtocolService>? logger = null)
    {
        _serial = serial;
        _logger = logger ?? NullLogger<ScpiProtocolService>.Instance;
    }

    /// <inheritdoc/>
    public async Task SetRotation(Axis axis, RotationDirection direction, double frequency, double amplitudeA, double amplitudeB, double phaseA, double phaseB, CancellationToken ct = default)
    {
        await _sequenceLock.WaitAsync(ct);
        try
        {
            await EnsureIndependentOutputSwitchingAsync("SetRotation", ct);
            await TurnOffAllCore(ct);
            await SetAllWaveforms(ScpiCommandBuilder.WaveformSine, ct);

            switch (axis)
            {
                case Axis.X:
                    await SendFreqAndAmp(2, frequency, amplitudeA, ct);
                    await SendFreqAndAmp(3, frequency, amplitudeB, ct);
                    await SetQuadraturePhaseAsync(2, 3, direction, phaseA, phaseB, ct);
                    await TurnOnChannels(2, 3, ct);
                    await LogOutputStatesAsync("SetRotation X after ON", ct);
                    break;
                case Axis.Y:
                    await SendFreqAndAmp(1, frequency, amplitudeA, ct);
                    await SendFreqAndAmp(3, frequency, amplitudeB, ct);
                    await SetQuadraturePhaseAsync(1, 3, direction, phaseA, phaseB, ct);
                    await TurnOnChannels(1, 3, ct);
                    await LogOutputStatesAsync("SetRotation Y after ON", ct);
                    break;
                case Axis.Z:
                    await SendFreqAndAmp(1, frequency, amplitudeA, ct);
                    await SendFreqAndAmp(2, frequency, amplitudeB, ct);
                    await SetQuadraturePhaseAsync(1, 2, direction, phaseA, phaseB, ct);
                    await TurnOnChannels(1, 2, ct);
                    await LogOutputStatesAsync("SetRotation Z after ON", ct);
                    break;
            }
        }
        finally
        {
            _sequenceLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task SetConicalSwing(Axis axis, RotationDirection direction, double frequency, double offset, double amplitudeA, double amplitudeB, double phaseA, double phaseB, CancellationToken ct = default)
    {
        await _sequenceLock.WaitAsync(ct);
        try
        {
            await EnsureIndependentOutputSwitchingAsync("SetConicalSwing", ct);
            await TurnOffAllCore(ct);

            // 波形分配参照 FY8300 协议各通道波形代码映射：
            // CH1: 6=直流波, CH2: 5=直流波, CH3: 6=直流波
            // 偏置轴用直流，另外两轴用正弦
            switch (axis)
            {
                case Axis.X:
                    // X 轴偏置 → CH1 直流(6), CH2/CH3 正弦旋转
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(1, ScpiCommandBuilder.WaveformDc), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(2, ScpiCommandBuilder.WaveformSine), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(3, ScpiCommandBuilder.WaveformSine), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetOffset(1, offset), ct);
                    await SendFreqAndAmp(2, frequency, amplitudeA, ct);
                    await SendFreqAndAmp(3, frequency, amplitudeB, ct);
                    await SetQuadraturePhaseAsync(2, 3, direction, phaseA, phaseB, ct);
                    await TurnOnChannels(1, 2, 3, ct);
                    await LogOutputStatesAsync("SetConicalSwing X after ON", ct);
                    break;
                case Axis.Y:
                    // Y 轴偏置 → CH2 直流(5), CH1/CH3 正弦旋转
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(1, ScpiCommandBuilder.WaveformSine), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(2, ScpiCommandBuilder.WaveformDcOffset), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(3, ScpiCommandBuilder.WaveformSine), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetOffset(2, offset), ct);
                    await SendFreqAndAmp(1, frequency, amplitudeA, ct);
                    await SendFreqAndAmp(3, frequency, amplitudeB, ct);
                    await SetQuadraturePhaseAsync(1, 3, direction, phaseA, phaseB, ct);
                    await TurnOnChannels(1, 2, 3, ct);
                    await LogOutputStatesAsync("SetConicalSwing Y after ON", ct);
                    break;
                case Axis.Z:
                    // Z 轴偏置 → CH3 直流(6), CH1/CH2 正弦旋转
                    // [修复] 原代码此处使用 WaveformDcOffset(5)，FY8300 CH3 代码 5=可调脉冲波；
                    // 协议规定 CH3 直流应使用代码 6
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(1, ScpiCommandBuilder.WaveformSine), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(2, ScpiCommandBuilder.WaveformSine), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(3, ScpiCommandBuilder.WaveformDc), ct);
                    await _serial.SendCommandAsync(ScpiCommandBuilder.SetOffset(3, offset), ct);
                    await SendFreqAndAmp(1, frequency, amplitudeA, ct);
                    await SendFreqAndAmp(2, frequency, amplitudeB, ct);
                    await SetQuadraturePhaseAsync(1, 2, direction, phaseA, phaseB, ct);
                    await TurnOnChannels(1, 2, 3, ct);
                    await LogOutputStatesAsync("SetConicalSwing Z after ON", ct);
                    break;
            }
        }
        finally
        {
            _sequenceLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task SetShakingSwing(Axis axis, double frequency, double amplitude, double phase, CancellationToken ct = default)
    {
        await _sequenceLock.WaitAsync(ct);
        try
        {
            await EnsureIndependentOutputSwitchingAsync("SetShakingSwing", ct);
            await TurnOffAllCore(ct);
            await SetAllWaveforms(ScpiCommandBuilder.WaveformSine, ct);

            int channel = axis switch { Axis.X => 1, Axis.Y => 2, Axis.Z => 3, _ => 1 };
            await SendFreqAndAmp(channel, frequency, amplitude, ct);
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(channel, phase), ct);
            await SendOutputCommand(channel, true, ct);
            await LogOutputStatesAsync($"SetShakingSwing {axis} after ON", ct);
        }
        finally
        {
            _sequenceLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task SetDirectional(double offsetX, double offsetY, double offsetZ, CancellationToken ct = default)
    {
        await _sequenceLock.WaitAsync(ct);
        try
        {
            await EnsureIndependentOutputSwitchingAsync("SetDirectional", ct);
            await TurnOffAllCore(ct);

            // 定向模式三通道均输出直流：
            // CH1 代码 6=直流波 ✅, CH2 代码 5=直流波 ✅, CH3 代码 6=直流波 ✅
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(1, ScpiCommandBuilder.WaveformDc), ct);
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(2, ScpiCommandBuilder.WaveformDcOffset), ct);
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(3, ScpiCommandBuilder.WaveformDc), ct);

            await _serial.SendCommandAsync(ScpiCommandBuilder.SetOffset(1, offsetX), ct);
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetOffset(2, offsetY), ct);
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetOffset(3, offsetZ), ct);
            await TurnOnChannels(1, 2, 3, ct);
            await LogOutputStatesAsync("SetDirectional after ON", ct);
        }
        finally
        {
            _sequenceLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task TurnOffAll(CancellationToken ct = default)
    {
        await _sequenceLock.WaitAsync(ct);
        try
        {
            await EnsureIndependentOutputSwitchingAsync("TurnOffAll", ct);
            await TurnOffAllCore(ct);
            await LogOutputStatesAsync("TurnOffAll after OFF", ct);
        }
        finally
        {
            _sequenceLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<bool> PingAsync(CancellationToken ct = default)
    {
        // 发送 UID 查询命令检测设备是否真正在线（FY8300 协议 Rev1.2 第 5 页）
        try
        {
            var response = await _serial.QueryAsync(ScpiCommandBuilder.ReadId(), ct);
            return !string.IsNullOrWhiteSpace(response);
        }
        catch
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<ChannelReadback> ReadChannelAsync(int channel, CancellationToken ct = default)
    {
        await _sequenceLock.WaitAsync(ct);
        try
        {
            return await ReadChannelCoreAsync(channel, ct);
        }
        finally
        {
            _sequenceLock.Release();
        }
    }

    private async Task<ChannelReadback> ReadChannelCoreAsync(int channel, CancellationToken ct)
    {
        async Task<string> SafeQuery(string cmd)
        {
            try { return await _serial.QueryAsync(cmd, ct); }
            catch { return ""; }
        }

        string deviceOutput = await SafeQuery(ScpiCommandBuilder.ReadOutput(channel));

        return new ChannelReadback
        {
            Frequency = FormatFrequencyReadback(await SafeQuery(ScpiCommandBuilder.ReadFrequency(channel))),
            Amplitude = FormatAmplitudeReadback(await SafeQuery(ScpiCommandBuilder.ReadAmplitude(channel))),
            Offset = FormatOffsetReadback(await SafeQuery(ScpiCommandBuilder.ReadOffset(channel))),
            Waveform = await SafeQuery(ScpiCommandBuilder.ReadWaveform(channel)),
            Phase = FormatPhaseReadback(await SafeQuery(ScpiCommandBuilder.ReadPhase(channel))),
            OutputState = FormatOutputState(deviceOutput),
        };
    }

    // ── 私有辅助方法 ──

    private async Task SetAllWaveforms(int waveform, CancellationToken ct)
    {
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(1, waveform), ct);
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(2, waveform), ct);
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetWaveform(3, waveform), ct);
    }

    private async Task TurnOffAllCore(CancellationToken ct)
    {
        await SendOutputCommand(1, false, ct);
        await SendOutputCommand(2, false, ct);
        await SendOutputCommand(3, false, ct);
        await ResetAllChannelParameters(ct);
    }

    private async Task ResetAllChannelParameters(CancellationToken ct)
    {
        for (int channel = 1; channel <= 3; channel++)
        {
            await ResetParameterWithReadbackAsync(
                channel,
                "frequency",
                [ScpiCommandBuilder.SetFrequency(channel, 0)],
                ScpiCommandBuilder.ReadFrequency(channel),
                IsZeroReadback,
                ct);

            await ResetParameterWithReadbackAsync(
                channel,
                "amplitude",
                [
                    ScpiCommandBuilder.SetAmplitude(channel, 0),
                    SetAmplitudeRaw(channel, "0"),
                    SetAmplitudeRaw(channel, "00000")
                ],
                ScpiCommandBuilder.ReadAmplitude(channel),
                IsZeroReadback,
                ct);

            await ResetParameterWithReadbackAsync(
                channel,
                "offset",
                [ScpiCommandBuilder.SetOffset(channel, 0)],
                ScpiCommandBuilder.ReadOffset(channel),
                IsOffsetZeroReadback,
                ct);

            await ResetParameterWithReadbackAsync(
                channel,
                "phase",
                [ScpiCommandBuilder.SetPhase(channel, 0)],
                ScpiCommandBuilder.ReadPhase(channel),
                IsZeroReadback,
                ct);
        }
    }

    private async Task ResetParameterWithReadbackAsync(
        int channel,
        string parameterName,
        IReadOnlyList<string> commands,
        string readCommand,
        Func<string, bool> isExpected,
        CancellationToken ct)
    {
        for (int attempt = 1; attempt <= ParameterResetAttempts; attempt++)
        {
            string command = commands[Math.Min(attempt - 1, commands.Count - 1)];
            await _serial.SendCommandAsync(command, ct);
            await Task.Delay(ParameterResetReadbackDelayMs, ct);

            string raw = await SafeQueryParameterAsync(readCommand, ct);
            if (isExpected(raw))
            {
                _logger.LogDebug(
                    "PARAMETER RESET CH{Channel} {Parameter}: command={Command} raw={Raw} attempt={Attempt}",
                    channel,
                    parameterName,
                    command,
                    raw,
                    attempt);
                return;
            }

            if (attempt < ParameterResetAttempts)
            {
                _logger.LogWarning(
                    "PARAMETER RESET RETRY CH{Channel} {Parameter}: command={Command} raw={Raw} attempt={Attempt}",
                    channel,
                    parameterName,
                    command,
                    raw,
                    attempt);
            }
            else
            {
                _logger.LogWarning(
                    "PARAMETER RESET FAILED CH{Channel} {Parameter}: command={Command} raw={Raw} attempts={Attempts}",
                    channel,
                    parameterName,
                    command,
                    raw,
                    attempt);
            }
        }
    }

    private async Task<string> SafeQueryParameterAsync(string command, CancellationToken ct)
    {
        try
        {
            return await _serial.QueryAsync(command, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "PARAMETER RESET READBACK failed for {Command}", command);
            return "";
        }
    }

    private static bool IsZeroReadback(string raw)
    {
        return double.TryParse(raw.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value)
            && Math.Abs(value) < 0.000001;
    }

    private static bool IsOffsetZeroReadback(string raw)
    {
        if (!double.TryParse(raw.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
            return false;

        return Math.Abs(value) < 0.000001 || Math.Abs(value - 10000.0) < 0.000001;
    }

    private static string SetAmplitudeRaw(int channel, string value)
    {
        string prefix = channel switch
        {
            1 => "WMA",
            2 => "WFA",
            3 => "TFA",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };

        return prefix + value;
    }

    private async Task EnsureIndependentOutputSwitchingAsync(string context, CancellationToken ct)
    {
        int[] syncTypes = [0, 1, 2, 3, 7];
        var states = new List<string>();

        foreach (int syncType in syncTypes)
        {
            string before = await QuerySyncStateAsync(syncType, ct);
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetSync(syncType, false), ct);
            states.Add($"RSA{syncType}:{before}->USD{syncType}");
        }

        _logger.LogInformation(
            "SYNC READBACK {Context}: independent channel sync {States}",
            context,
            string.Join(" ", states));
    }

    private async Task<string> QuerySyncStateAsync(int syncType, CancellationToken ct)
    {
        try
        {
            return await _serial.QueryAsync(ScpiCommandBuilder.ReadSync(syncType), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SYNC READBACK failed for RSA{SyncType}", syncType);
            return "<error>";
        }
    }

    private async Task LogOutputStatesAsync(string context, CancellationToken ct)
    {
        string ch1 = await QueryOutputStateAsync(1, ct);
        string ch2 = await QueryOutputStateAsync(2, ct);
        string ch3 = await QueryOutputStateAsync(3, ct);

        _logger.LogInformation(
            "OUTPUT READBACK {Context}: CH1 cmd={Ch1Cmd} dev(RMN)={Ch1} CH2 cmd={Ch2Cmd} dev(RFN)={Ch2} CH3 cmd={Ch3Cmd} dev(RTN)={Ch3}",
            context,
            FormatCommandedOutput(1),
            ch1,
            FormatCommandedOutput(2),
            ch2,
            FormatCommandedOutput(3),
            ch3);
    }

    private async Task<string> QueryOutputStateAsync(int channel, CancellationToken ct)
    {
        try
        {
            return await _serial.QueryAsync(ScpiCommandBuilder.ReadOutput(channel), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "OUTPUT READBACK failed for CH{Channel}", channel);
            return "<error>";
        }
    }

    private async Task SendFreqAndAmp(int channel, double frequency, double amplitude, CancellationToken ct)
    {
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetFrequency(channel, frequency), ct);
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetAmplitude(channel, amplitude), ct);
    }

    private async Task SendOutputCommand(int channel, bool on, CancellationToken ct)
    {
        var command = ScpiCommandBuilder.SetOutput(channel, on);

        for (var attempt = 1; attempt <= OutputVerificationAttempts; attempt++)
        {
            await _serial.SendCommandAsync(command, ct);
            _commandedOutputStates[channel] = on;

            await Task.Delay(OutputReadbackDelayMs, ct);
            string rawState = await QueryOutputStateAsync(channel, ct);
            bool? actualState = ParseOutputState(rawState);

            if (actualState == on)
            {
                _logger.LogDebug(
                    "OUTPUT VERIFY CH{Channel}: expected={Expected} actual={Actual} raw={Raw} attempt={Attempt}",
                    channel,
                    FormatOutputState(on),
                    FormatOutputState(actualState),
                    rawState,
                    attempt);
                return;
            }

            if (attempt == OutputVerificationAttempts)
            {
                _logger.LogWarning(
                    "OUTPUT VERIFY FAILED CH{Channel}: expected={Expected} actual={Actual} raw={Raw} attempts={Attempts}",
                    channel,
                    FormatOutputState(on),
                    FormatOutputState(actualState),
                    rawState,
                    attempt);
                return;
            }

            _logger.LogWarning(
                "OUTPUT VERIFY RETRY CH{Channel}: expected={Expected} actual={Actual} raw={Raw} attempt={Attempt}",
                channel,
                FormatOutputState(on),
                FormatOutputState(actualState),
                rawState,
                attempt);
        }
    }

    private string FormatCommandedOutput(int channel)
    {
        return _commandedOutputStates[channel] ? "ON" : "OFF";
    }

    private static bool? ParseOutputState(string rawState)
    {
        if (!int.TryParse(rawState.Trim(), out int value))
            return null;

        return value > 0;
    }

    private static string FormatOutputState(string rawState)
    {
        bool? state = ParseOutputState(rawState);
        return state.HasValue ? FormatOutputState(state) : "UNKNOWN";
    }

    private static string FormatOutputState(bool? state)
    {
        return state switch
        {
            true => "ON",
            false => "OFF",
            _ => "UNKNOWN"
        };
    }

    private static string FormatFrequencyReadback(string raw)
    {
        if (!double.TryParse(raw.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
            return raw;

        double frequencyKhz = value / 1000.0;
        return frequencyKhz.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string FormatAmplitudeReadback(string raw)
    {
        var trimmed = raw.Trim();
        if (!double.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
            return raw;

        double amplitudeV = trimmed.Contains('.') && value <= 20.0 ? value : value / 10000.0;
        return amplitudeV.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string FormatOffsetReadback(string raw)
    {
        var trimmed = raw.Trim();
        if (!double.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
            return raw;

        if (trimmed.Contains('.') || value == 0)
            return value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        double offsetV = (value - 10000.0) / 1000.0;
        return offsetV.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string FormatPhaseReadback(string raw)
    {
        var trimmed = raw.Trim();
        if (!double.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
            return raw;

        double phaseDegrees;
        if (trimmed.Contains('.') && value <= 360.0)
            phaseDegrees = value;
        else if (value >= 10000.0)
            phaseDegrees = value / 1000.0;
        else
            phaseDegrees = value / 10.0;

        return phaseDegrees.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task SetQuadraturePhaseAsync(int firstChannel, int secondChannel, RotationDirection direction, double firstElectricalPhase, double secondElectricalPhase, CancellationToken ct)
    {
        if (direction == RotationDirection.Forward)
        {
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(firstChannel, firstElectricalPhase), ct);
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(secondChannel, 90 + secondElectricalPhase), ct);
        }
        else
        {
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(firstChannel, 90 + firstElectricalPhase), ct);
            await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(secondChannel, secondElectricalPhase), ct);
        }
    }

    private async Task TurnOnChannels(int a, int b, CancellationToken ct)
    {
        await SendOutputCommand(a, true, ct);
        await SendOutputCommand(b, true, ct);
    }

    private async Task TurnOnChannels(int a, int b, int c, CancellationToken ct)
    {
        await SendOutputCommand(a, true, ct);
        await SendOutputCommand(b, true, ct);
        await SendOutputCommand(c, true, ct);
    }
}
