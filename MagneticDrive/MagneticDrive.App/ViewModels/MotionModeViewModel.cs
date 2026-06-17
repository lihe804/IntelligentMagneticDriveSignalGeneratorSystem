using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;
using MagneticDrive.Views;
using Microsoft.Extensions.Logging.Abstractions;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 所有运动模式 ViewModel 的抽象基类。
/// 封装了串口连接、信号输出控制、物理量换算等各运动模式共用的逻辑。
/// </summary>
public abstract partial class MotionModeViewModel : ObservableObject
{
    protected readonly ISerialPortService SerialPort;
    protected readonly IScpiProtocolService Protocol;
    protected readonly SystemSettings Settings;
    protected readonly DeviceSessionService Session;

    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isOutputting;
    [ObservableProperty] private string _connectionStatus = "未连接";

    public bool CanStartOutput => IsConnected && !IsOutputting;

    protected MotionModeViewModel(
        ISerialPortService serialPort,
        IScpiProtocolService protocol,
        SystemSettings settings,
        DeviceSessionService? session = null)
    {
        SerialPort = serialPort;
        Protocol = protocol;
        Settings = settings;
        Session = session ?? new DeviceSessionService(serialPort, protocol, settings, NullLogger<DeviceSessionService>.Instance);
        Session.PropertyChanged += (_, _) => SyncSessionState();
        SyncSessionState();
    }

    [RelayCommand]
    protected async Task ConnectAsync()
    {
        await Session.ConnectAsync();
        SyncSessionState();
    }

    [RelayCommand]
    protected async Task StopOutputAsync()
    {
        await Session.StopOutputAsync();
        SyncSessionState();
    }

    protected double CalculateVoltage(double magneticField_mT, AxisParameters device, PowerAxisParameters power, double frequency_Hz)
    {
        return PhysicsService.MagneticFieldToSignalVoltage(
            targetFieldPeak_mT: magneticField_mT,
            coilConstant_mTPerA: device.CoilConstant,
            totalResistance_Ohm: device.Resistance + power.OutputResistance,
            inductance_mH: device.GetInductanceAt(frequency_Hz),
            amplifierGain: power.Gain,
            frequency_Hz: frequency_Hz);
    }

    protected double CalculateDcVoltage(double magneticField_mT, AxisParameters device, PowerAxisParameters power)
    {
        return PhysicsService.MagneticFieldToDcVoltage(
            targetField_mT: magneticField_mT,
            coilConstant_mTPerA: device.CoilConstant,
            totalResistance_Ohm: device.Resistance + power.OutputResistance,
            amplifierGain: power.Gain);
    }

    protected double GetMaxFrequency(double magneticField_mT, AxisParameters device, PowerAxisParameters power)
    {
        return PhysicsService.CalculateMaxFrequency(
            targetFieldPeak_mT: magneticField_mT,
            coilConstant_mTPerA: device.CoilConstant,
            totalResistance_Ohm: device.Resistance + power.OutputResistance,
            inductance_mH: device.Inductance,
            amplifierMaxOutputVpp: power.MaxOutputVoltage,
            amplifierGain: power.Gain);
    }

    protected double GetMaxMagneticField(AxisParameters deviceA, AxisParameters deviceB)
    {
        return Math.Min(
            deviceA.CoilConstant * deviceA.MaxCurrent,
            deviceB.CoilConstant * deviceB.MaxCurrent);
    }

    protected virtual (bool Valid, string? Message) ValidateInput()
    {
        if (!IsConnected)
            return (false, "请先连接设备再开始输出。");
        if (Session.IsOutputting)
            return (false, "当前正在输出，请先停止输出后再开始。");
        return (true, null);
    }

    protected bool CheckValidOrWarn()
    {
        var (valid, message) = ValidateInput();
        if (!valid)
            ThemedMessageBox.Show(message ?? "输入参数无效", "安全校验", System.Windows.MessageBoxImage.Warning);
        return valid;
    }

    protected void MarkOutputStarted(string modeName)
    {
        Session.MarkOutputStarted(modeName);
        SyncSessionState();
    }

    [ObservableProperty] private string _readbackStatus = "";

    [RelayCommand]
    protected async Task ReadbackAsync(string channelStr)
    {
        if (!int.TryParse(channelStr, out var channel)) return;

        if (!IsConnected)
        {
            ReadbackStatus = "未连接，无法回读";
            return;
        }

        try
        {
            var data = await Protocol.ReadChannelAsync(channel);
            var axis = channel switch { 1 => "X", 2 => "Y", 3 => "Z", _ => "?" };
            ReadbackStatus = $"{axis}轴 CH{channel}: 频率={data.Frequency} 幅值={data.Amplitude}V 偏置={data.Offset}V 波形={data.Waveform} 相位={data.Phase}° 输出={data.OutputState}";
        }
        catch
        {
            ReadbackStatus = "回读失败，请检查设备连接";
        }
    }

    private void SyncSessionState()
    {
        IsConnected = Session.IsConnected;
        IsOutputting = Session.IsOutputting;
        ConnectionStatus = Session.ConnectionStatus;
        OnPropertyChanged(nameof(CanStartOutput));
    }
}
