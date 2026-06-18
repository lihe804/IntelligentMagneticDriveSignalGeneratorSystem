using MagneticDrive.Models;

namespace MagneticDrive.Services;

/// <summary>
/// SCPI 协议编排服务接口。
/// 将高层运动语义（旋转、摆动、定向等）转换为有序的 SCPI 命令序列。
/// </summary>
public interface IScpiProtocolService
{
    Task SetRotation(Axis axis, RotationDirection direction, double frequency, double amplitudeA, double amplitudeB, double phaseA, double phaseB, CancellationToken ct = default);
    Task SetConicalSwing(Axis axis, RotationDirection direction, double frequency, double offset, double amplitudeA, double amplitudeB, double phaseA, double phaseB, CancellationToken ct = default);
    Task SetShakingSwing(Axis axis, double frequency, double amplitude, double phase, CancellationToken ct = default);
    Task SetDirectional(double offsetX, double offsetY, double offsetZ, CancellationToken ct = default);
    Task TurnOffAll(CancellationToken ct = default);
    Task<bool> PingAsync(CancellationToken ct = default);

    /// <summary>回读指定通道的全部状态参数。</summary>
    Task<ChannelReadback> ReadChannelAsync(int channel, CancellationToken ct = default);
}

/// <summary>通道回读数据。</summary>
public sealed class ChannelReadback
{
    public string Frequency { get; init; } = "";
    public string Amplitude { get; init; } = "";
    public string Offset { get; init; } = "";
    public string Waveform { get; init; } = "";
    public string Phase { get; init; } = "";
    public string OutputState { get; init; } = "";
}
