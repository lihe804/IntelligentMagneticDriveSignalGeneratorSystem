using System.IO.Ports;
using System.Threading.Channels;
using MagneticDrive.Models;
using Microsoft.Extensions.Logging;

namespace MagneticDrive.Services;

/// <summary>
/// 串口通信服务实现。
/// 生产者-消费者模式：SendCommandAsync 写入 Channel，后台 WriteLoop 逐条发送。
/// 命令间 5ms 延迟，队列容量 256，有界背压保护。
/// </summary>
public sealed class SerialPortService : ISerialPortService
{
    private static readonly TimeSpan DisconnectWaitTimeout = TimeSpan.FromSeconds(2);
    private const int WriteAckReadTimeoutMs = 500;
    private const int CommandWriteDelayMs = 20;

    private readonly ILogger<SerialPortService> _logger;
    private SerialPort? _port;
    private Channel<QueuedCommand>? _commandChannel;
    private Task? _writeLoop;
    private CancellationTokenSource? _cts;
    private CommunicationParameters? _activeParameters;
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    public bool IsConnected => _port is { IsOpen: true };

    public SerialPortService(ILogger<SerialPortService> logger)
    {
        _logger = logger;
    }

    public async Task ConnectAsync(CommunicationParameters parameters, CancellationToken ct = default)
    {
        if (IsConnected && IsSamePortConfiguration(_activeParameters, parameters))
        {
            _logger.LogDebug("串口已连接且配置未变化，跳过重复连接: {Port}", parameters.PortName);
            return;
        }

        if (IsConnected)
        {
            _logger.LogInformation("串口配置变化，先断开当前连接: {Port}", _activeParameters?.PortName);
            await DisconnectAsync().ConfigureAwait(false);
        }

        _port = new SerialPort(parameters.PortName, parameters.BaudRate,
            parameters.Parity, parameters.DataBits, parameters.StopBits)
        {
            NewLine = "\n",
            ReadTimeout = 3000
        };

        _logger.LogInformation(
            "正在打开串口: Port={Port}, BaudRate={BaudRate}, DataBits={DataBits}, StopBits={StopBits}, Parity={Parity}",
            parameters.PortName,
            parameters.BaudRate,
            parameters.DataBits,
            parameters.StopBits,
            parameters.Parity);

        _port.Open();
        _activeParameters = CloneParameters(parameters);
        _cts = new CancellationTokenSource();
        _commandChannel = Channel.CreateBounded<QueuedCommand>(256);
        _writeLoop = Task.Run(() => WriteLoopAsync(_cts.Token), _cts.Token);

        _logger.LogInformation("串口 {Port} 已连接", parameters.PortName);
    }

    public async Task DisconnectAsync()
    {
        var cts = _cts;
        var commandChannel = _commandChannel;
        var writeLoop = _writeLoop;

        _cts = null;
        _commandChannel = null;
        _writeLoop = null;

        if (cts is not null)
        {
            await cts.CancelAsync();
            commandChannel?.Writer.TryComplete();
            CancelPendingCommands(commandChannel, new OperationCanceledException(cts.Token));

            if (writeLoop is not null)
            {
                try
                {
                    await writeLoop.WaitAsync(DisconnectWaitTimeout).ConfigureAwait(false);
                }
                catch (TimeoutException ex)
                {
                    _logger.LogWarning(ex, "等待串口写入循环结束超时，继续断开串口");
                }
            }

            cts.Dispose();
        }

        if (_port is { IsOpen: true })
        {
            _port.Close();
            _port.Dispose();
        }
        _port = null;
        _activeParameters = null;
        _logger.LogInformation("串口已断开");
    }

    public async ValueTask SendCommandAsync(string command, CancellationToken ct = default)
    {
        if (_commandChannel is null)
        {
            _logger.LogWarning("串口未连接，无法发送命令: {Command}", FormatCommand(command));
            throw new InvalidOperationException("串口未连接");
        }

        var queuedCommand = new QueuedCommand(command);
        _logger.LogDebug("SERIAL TX QUEUE {Command}", FormatCommand(command));
        await _commandChannel.Writer.WriteAsync(queuedCommand, ct).ConfigureAwait(false);
        await queuedCommand.Completion.Task.WaitAsync(ct).ConfigureAwait(false);
    }

    public async Task<string> QueryAsync(string command, CancellationToken ct = default)
    {
        if (_port is null || !_port.IsOpen)
        {
            _logger.LogWarning("串口未连接，无法查询命令: {Command}", FormatCommand(command));
            throw new InvalidOperationException("串口未连接");
        }

        _logger.LogDebug("串口查询等待 IO 锁: {Command}", FormatCommand(command));
        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                var port = _port;
                if (port is null || !port.IsOpen)
                {
                    _logger.LogWarning("串口查询时连接已断开: {Command}", FormatCommand(command));
                    throw new InvalidOperationException("串口未连接");
                }

                try
                {
                    // 清空输入缓冲区（丢弃之前可能的残留数据）
                    port.DiscardInBuffer();

                    _logger.LogDebug("SERIAL QUERY TX {Command}", FormatCommand(command));
                    port.WriteLine(command);

                    // 设备响应格式: [0x0A] + 数据实体 + 0x0A
                    // 第一个 0x0A 是应答确认，ReadLine 会读到空字符串
                    // 第二个才是实际数据
                    // 最多尝试 3 次读取，跳过空行
                    for (int i = 0; i < 3; i++)
                    {
                        var line = port.ReadLine();
                        _logger.LogDebug("SERIAL QUERY RX RAW {Line}", FormatCommand(line));
                        // 清理 \r 等控制字符
                        var cleaned = line.Trim('\r', '\n', ' ');
                        if (!string.IsNullOrEmpty(cleaned))
                        {
                            _logger.LogDebug("SERIAL QUERY RX DATA {Response}", FormatCommand(cleaned));
                            return cleaned;
                        }
                    }
                }
                catch (TimeoutException)
                {
                    _logger.LogWarning("串口查询超时: {Command}", FormatCommand(command));
                    return "";
                }

                _logger.LogWarning("串口查询未收到有效数据: {Command}", FormatCommand(command));
                return ""; // 超时或数据为空
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private async Task WriteLoopAsync(CancellationToken ct)
    {
        QueuedCommand? currentCommand = null;

        try
        {
            await foreach (var queuedCommand in _commandChannel!.Reader.ReadAllAsync(ct))
            {
                currentCommand = queuedCommand;
                await _ioLock.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    if (_port is { IsOpen: true })
                    {
                        _logger.LogDebug("SERIAL TX WRITE {Command}", FormatCommand(queuedCommand.Command));
                        _port.WriteLine(queuedCommand.Command);
                        DrainWriteAck(_port, queuedCommand.Command);
                        queuedCommand.Completion.TrySetResult();
                    }
                    else
                    {
                        _logger.LogWarning("串口发送时连接已断开: {Command}", FormatCommand(queuedCommand.Command));
                        queuedCommand.Completion.TrySetException(new InvalidOperationException("串口未连接"));
                    }
                }
                catch (Exception ex)
                {
                    queuedCommand.Completion.TrySetException(ex);
                    throw;
                }
                finally
                {
                    _ioLock.Release();
                    currentCommand = null;
                }

                await Task.Delay(CommandWriteDelayMs, ct);
            }
        }
        catch (OperationCanceledException)
        {
            currentCommand?.Completion.TrySetCanceled(ct);
            CancelPendingCommands(_commandChannel, new OperationCanceledException(ct));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "串口写入循环异常");
        }
    }

    private void DrainWriteAck(SerialPort port, string command)
    {
        var originalTimeout = port.ReadTimeout;
        port.ReadTimeout = WriteAckReadTimeoutMs;

        try
        {
            var ack = port.ReadLine();
            _logger.LogDebug("SERIAL TX ACK {Command}: {Ack}", FormatCommand(command), FormatCommand(ack));
        }
        catch (TimeoutException)
        {
            _logger.LogDebug("SERIAL TX ACK TIMEOUT {Command}", FormatCommand(command));
        }
        finally
        {
            port.ReadTimeout = originalTimeout;
        }
    }

    private sealed class QueuedCommand
    {
        public QueuedCommand(string command)
        {
            Command = command;
        }

        public string Command { get; }
        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private static void CancelPendingCommands(Channel<QueuedCommand>? commandChannel, Exception exception)
    {
        if (commandChannel is null)
            return;

        while (commandChannel.Reader.TryRead(out var queuedCommand))
            queuedCommand.Completion.TrySetException(exception);
    }

    private static string FormatCommand(string? command)
    {
        return string.IsNullOrEmpty(command)
            ? "<empty>"
            : command.Replace("\r", "\\r").Replace("\n", "\\n");
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
    }

    private static bool IsSamePortConfiguration(CommunicationParameters? current, CommunicationParameters next)
    {
        return current is not null
            && string.Equals(current.PortName, next.PortName, StringComparison.OrdinalIgnoreCase)
            && current.BaudRate == next.BaudRate
            && current.DataBits == next.DataBits
            && current.StopBits == next.StopBits
            && current.Parity == next.Parity;
    }

    private static CommunicationParameters CloneParameters(CommunicationParameters parameters)
    {
        return new CommunicationParameters
        {
            PortName = parameters.PortName,
            BaudRate = parameters.BaudRate,
            DataBits = parameters.DataBits,
            StopBits = parameters.StopBits,
            Parity = parameters.Parity
        };
    }
}
