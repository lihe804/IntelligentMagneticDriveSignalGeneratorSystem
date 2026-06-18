using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;
using MagneticDrive.Views;
using Microsoft.Extensions.Logging.Abstractions;
using System.Globalization;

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
    [ObservableProperty] private bool _isCh1Active;
    [ObservableProperty] private bool _isCh2Active;
    [ObservableProperty] private bool _isCh3Active;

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
        ClearActiveChannels();
        SyncSessionState();
    }

    protected MagneticCalculationResult CalculateAxis(
        Axis axis,
        double magneticField_mT,
        AxisParameters device,
        PowerAxisParameters power,
        double frequency_Hz)
    {
        return PhysicsService.Calculate(new MagneticCalculationInput
        {
            Axis = axis,
            CoilResistanceOhm = device.Resistance,
            AmplifierOutputResistanceOhm = power.OutputResistance,
            InductanceH = device.GetInductanceAt(frequency_Hz),
            FrequencyHz = frequency_Hz,
            CoilConstantMtPerA = device.CoilConstant,
            TargetMagneticFieldPeakMt = magneticField_mT,
            AmplifierGain = power.Gain,
            AmplifierMaxOutputVpp = power.MaxOutputVoltage,
            MaxCurrentPeakA = power.MaxOutputCurrent
        });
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
            inductanceH: device.GetMinimumInductance(),
            amplifierMaxOutputVpp: power.MaxOutputVoltage,
            amplifierGain: power.Gain);
    }

    protected bool ValidateCalculationOrWarn(params MagneticCalculationResult[] results)
    {
        var overloads = results.Where(r => r.IsOverload).ToArray();
        if (overloads.Length == 0)
            return true;

        string detail = string.Join(
            Environment.NewLine,
            overloads.Select(r => r.WarningMessage).Where(m => !string.IsNullOrWhiteSpace(m)));
        ThemedMessageBox.Show($"超载，禁止输出{Environment.NewLine}{detail}", "安全校验", System.Windows.MessageBoxImage.Warning);
        return false;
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

    protected async Task RunOutputAsync(string modeName, Func<CancellationToken, Task> outputAction, Action setActiveChannels)
    {
        await Session.RunOutputAsync(modeName, outputAction);
        setActiveChannels();
        SyncSessionState();
    }

    protected void MarkOutputStarted(string modeName)
    {
        Session.MarkOutputStarted(modeName);
        SyncSessionState();
    }

    protected void SetActiveChannels(params int[] channels)
    {
        IsCh1Active = channels.Contains(1);
        IsCh2Active = channels.Contains(2);
        IsCh3Active = channels.Contains(3);
    }

    protected void SetActiveChannelsForAxis(Axis axis)
    {
        SetActiveChannels(axis switch
        {
            Axis.X => [1],
            Axis.Y => [2],
            _ => [3]
        });
    }

    protected void SetActiveChannelsForRotationAxis(Axis axis)
    {
        SetActiveChannels(axis switch
        {
            Axis.X => [2, 3],
            Axis.Y => [1, 3],
            _ => [1, 2]
        });
    }

    protected void ClearActiveChannels()
    {
        SetActiveChannels();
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
            ReadbackStatus = $"{axis}轴 CH{channel}: 频率={data.Frequency}kHz 幅值={data.Amplitude}V Vpp={FormatAmplifierOutputVpp(channel, data.Amplitude)} 偏置={data.Offset}V 波形={data.Waveform} 相位={data.Phase}° 输出={data.OutputState}";
        }
        catch
        {
            ReadbackStatus = "回读失败，请检查设备连接";
        }
    }

    private string FormatAmplifierOutputVpp(int channel, string signalGeneratorVppText)
    {
        if (!double.TryParse(signalGeneratorVppText, NumberStyles.Float, CultureInfo.InvariantCulture, out double signalGeneratorVpp))
            return "--";

        double amplifiedVpp = signalGeneratorVpp * GetAmplifierGain(channel);
        return $"{amplifiedVpp:F3}Vpp";
    }

    private double GetAmplifierGain(int channel)
    {
        return channel switch
        {
            1 => Settings.Power.X.Gain,
            2 => Settings.Power.Y.Gain,
            3 => Settings.Power.Z.Gain,
            _ => 1.0
        };
    }

    private void SyncSessionState()
    {
        IsConnected = Session.IsConnected;
        IsOutputting = Session.IsOutputting;
        ConnectionStatus = Session.ConnectionStatus;
        if (!IsOutputting)
            ClearActiveChannels();
        OnPropertyChanged(nameof(CanStartOutput));
    }
}
