using MagneticDrive.Models;

namespace MagneticDrive.Services;

/// <summary>
/// 串口通信服务接口。
/// 提供与 FY8300 信号发生器的异步串口通信能力，支持命令发送和查询响应。
/// </summary>
public interface ISerialPortService : IAsyncDisposable
{
    bool IsConnected { get; }

    Task ConnectAsync(CommunicationParameters parameters, CancellationToken ct = default);
    Task DisconnectAsync();

    ValueTask SendCommandAsync(string command, CancellationToken ct = default);
    Task<string> QueryAsync(string command, CancellationToken ct = default);
}
