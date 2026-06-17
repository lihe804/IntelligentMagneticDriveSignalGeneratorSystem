using CommunityToolkit.Mvvm.ComponentModel;
using MagneticDrive.Models;
using Microsoft.Extensions.Logging;

namespace MagneticDrive.Services;

/// <summary>
/// 全局设备会话状态。连接和输出状态只维护一份，所有模式页面共享。
/// </summary>
public partial class DeviceSessionService : ObservableObject
{
    private readonly ISerialPortService _serialPort;
    private readonly IScpiProtocolService _protocol;
    private readonly SystemSettings _settings;
    private readonly ILogger<DeviceSessionService> _logger;

    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isOutputting;
    [ObservableProperty] private string _connectionStatus = "未连接";
    [ObservableProperty] private string _activeModeName = "";

    public bool CanNavigate => !IsOutputting;

    public DeviceSessionService(
        ISerialPortService serialPort,
        IScpiProtocolService protocol,
        SystemSettings settings,
        ILogger<DeviceSessionService> logger)
    {
        _serialPort = serialPort;
        _protocol = protocol;
        _settings = settings;
        _logger = logger;
    }

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (IsOutputting)
        {
            _logger.LogWarning("正在输出，不能重新连接设备");
            return;
        }

        try
        {
            await _serialPort.ConnectAsync(_settings.Communication, ct);
            var alive = await _protocol.PingAsync(ct);
            IsConnected = alive;
            ConnectionStatus = alive ? "通讯正常" : "通讯失败";
            _logger.LogInformation(alive ? "设备连接成功" : "设备连接失败，未收到设备响应");
        }
        catch (Exception ex)
        {
            IsConnected = false;
            ConnectionStatus = "通讯失败";
            _logger.LogError(ex, "设备连接失败");
        }
    }

    public async Task StopOutputAsync(CancellationToken ct = default)
    {
        if (!IsConnected)
        {
            _logger.LogWarning("未连接设备，无法停止输出");
            return;
        }

        await _protocol.TurnOffAll(ct);
        IsOutputting = false;
        ActiveModeName = "";
        _logger.LogInformation("已停止输出");
    }

    public void MarkOutputStarted(string modeName)
    {
        IsOutputting = true;
        ActiveModeName = modeName;
        _logger.LogInformation("{ModeName} 已开始输出", modeName);
    }

    partial void OnIsOutputtingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanNavigate));
    }
}
