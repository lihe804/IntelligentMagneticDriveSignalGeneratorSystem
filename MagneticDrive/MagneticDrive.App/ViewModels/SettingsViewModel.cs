using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;
using System.IO.Ports;

namespace MagneticDrive.ViewModels;

/// <summary>
/// 参数设置 ViewModel，管理系统所有可配置参数的编辑与持久化。
/// 将 settings.xml 中的层级结构（设备参数/功放参数/通信参数）展平为独立属性，
/// 方便 UI 直接绑定到各个输入控件。保存时重新组装为层级结构写回 XML。
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly IConfigurationService _configService;
    private readonly SystemSettings _runtimeSettings;

    // ===== 线圈设备参数（三轴） =====
    /// <summary>X 轴线圈常数 (mT/A)，表示单位电流产生的磁场强度</summary>
    [ObservableProperty] private double _coilConstantX;
    /// <summary>Y 轴线圈常数 (mT/A)</summary>
    [ObservableProperty] private double _coilConstantY;
    /// <summary>Z 轴线圈常数 (mT/A)</summary>
    [ObservableProperty] private double _coilConstantZ;
    /// <summary>X 轴线圈直流电阻 (Ohm)</summary>
    [ObservableProperty] private double _resistanceX;
    /// <summary>Y 轴线圈直流电阻 (Ohm)</summary>
    [ObservableProperty] private double _resistanceY;
    /// <summary>Z 轴线圈直流电阻 (Ohm)</summary>
    [ObservableProperty] private double _resistanceZ;
    /// <summary>X 轴线圈电感 (H)，影响高频时的感抗</summary>
    [ObservableProperty] private double _inductanceX;
    /// <summary>Y 轴线圈电感 (H)</summary>
    [ObservableProperty] private double _inductanceY;
    /// <summary>Z 轴线圈电感 (H)</summary>
    [ObservableProperty] private double _inductanceZ;
    /// <summary>X 轴线圈允许的最大电流 (A)，超过可能烧毁线圈</summary>
    [ObservableProperty] private double _maxCurrentX;
    /// <summary>Y 轴线圈最大电流 (A)</summary>
    [ObservableProperty] private double _maxCurrentY;
    /// <summary>Z 轴线圈最大电流 (A)</summary>
    [ObservableProperty] private double _maxCurrentZ;

    // ===== 动态电感补偿表（电感-频率，客户表使用 10/20/30/40 Hz） =====
    [ObservableProperty] private double _indL0HzX;   [ObservableProperty] private double _indL10HzX;
    [ObservableProperty] private double _indL20HzX;  [ObservableProperty] private double _indL30HzX;
    [ObservableProperty] private double _indL40HzX;  [ObservableProperty] private double _indL50HzX;
    [ObservableProperty] private double _indL0HzY;   [ObservableProperty] private double _indL10HzY;
    [ObservableProperty] private double _indL20HzY;  [ObservableProperty] private double _indL30HzY;
    [ObservableProperty] private double _indL40HzY;  [ObservableProperty] private double _indL50HzY;
    [ObservableProperty] private double _indL0HzZ;   [ObservableProperty] private double _indL10HzZ;
    [ObservableProperty] private double _indL20HzZ;  [ObservableProperty] private double _indL30HzZ;
    [ObservableProperty] private double _indL40HzZ;  [ObservableProperty] private double _indL50HzZ;

    /// <summary>电感补偿表的固定频率点 (Hz)</summary>
    public static readonly double[] InductanceFreqPoints = [0, 10, 20, 30, 40, 50];

    /// <summary>线圈参数页轴向下拉选项。</summary>
    public string[] CoilAxisOptions => ["X 轴", "Y 轴", "Z 轴"];

    /// <summary>线圈参数页当前编辑的轴向。</summary>
    [ObservableProperty] private string _selectedCoilAxis = "X 轴";

    // ===== 功放参数（三轴） =====
    /// <summary>X 轴功放最大输出电流 (A)</summary>
    [ObservableProperty] private double _maxOutputCurrentX;
    /// <summary>Y 轴功放最大输出电流 (A)</summary>
    [ObservableProperty] private double _maxOutputCurrentY;
    /// <summary>Z 轴功放最大输出电流 (A)</summary>
    [ObservableProperty] private double _maxOutputCurrentZ;
    /// <summary>X 轴功放最大输出电压 (V)，决定频率上限</summary>
    [ObservableProperty] private double _maxOutputVoltageX;
    /// <summary>Y 轴功放最大输出电压 (V)</summary>
    [ObservableProperty] private double _maxOutputVoltageY;
    /// <summary>Z 轴功放最大输出电压 (V)</summary>
    [ObservableProperty] private double _maxOutputVoltageZ;
    /// <summary>X 轴功放电压增益（倍数），信号发生器电压 x 增益 = 功放输出电压</summary>
    [ObservableProperty] private double _gainX;
    /// <summary>Y 轴功放电压增益</summary>
    [ObservableProperty] private double _gainY;
    /// <summary>Z 轴功放电压增益</summary>
    [ObservableProperty] private double _gainZ;
    /// <summary>X 轴功放输出阻抗 (Ohm)，与线圈电阻串联影响实际电流</summary>
    [ObservableProperty] private double _outputResistanceX;
    /// <summary>Y 轴功放输出阻抗 (Ohm)</summary>
    [ObservableProperty] private double _outputResistanceY;
    /// <summary>Z 轴功放输出阻抗 (Ohm)</summary>
    [ObservableProperty] private double _outputResistanceZ;

    // ===== 通信参数 =====
    /// <summary>信号发生器串口端口名（如 COM1、COM3）</summary>
    [ObservableProperty] private string _portName = "COM1";
    /// <summary>串口波特率，需与信号发生器固件设置一致</summary>
    [ObservableProperty] private int _baudRate = 115200;
    /// <summary>数据位长度（7 或 8）</summary>
    [ObservableProperty] private int _dataBits = 8;
    /// <summary>停止位数（1 或 2）</summary>
    [ObservableProperty] private int _stopBits = 1;
    /// <summary>校验方式（None/Odd/Even）</summary>
    [ObservableProperty] private string _parity = "None";
    /// <summary>UI 刷新频率 (Hz)，控制界面数据更新速率</summary>
    [ObservableProperty] private double _refreshFrequency = 1.0;

    /// <summary>系统当前可用的串口列表，供下拉框绑定</summary>
    public string[] AvailablePorts => SerialPort.GetPortNames();

    /// <summary>常用波特率选项</summary>
    public int[] BaudRates => [9600, 19200, 38400, 57600, 115200];

    /// <summary>数据位选项</summary>
    public int[] DataBitsOptions => [7, 8];

    /// <summary>停止位选项</summary>
    public int[] StopBitsOptions => [1, 2];

    /// <summary>校验方式选项</summary>
    public string[] ParityOptions => ["None", "Odd", "Even"];

    /// <summary>刷新频率预设选项 (Hz)</summary>
    public double[] RefreshOptions => [0.2, 0.5, 1, 2, 3, 4, 5, 10];

    public SettingsViewModel(IConfigurationService configService, SystemSettings runtimeSettings)
    {
        _configService = configService;
        _runtimeSettings = runtimeSettings;
        LoadFromSettings();
    }

    /// <summary>
    /// 保存当前 UI 上的所有参数到 settings.xml。
    /// 将展平的属性重新组装为层级结构的 SystemSettings 对象后序列化。
    /// </summary>
    [RelayCommand]
    private void Save()
    {
        var settings = new SystemSettings
        {
            Device = new DeviceParameters
            {
                X = NewAxis(CoilConstantX, ResistanceX, InductanceX, MaxCurrentX, IndL0HzX, IndL10HzX, IndL20HzX, IndL30HzX, IndL40HzX, IndL50HzX),
                Y = NewAxis(CoilConstantY, ResistanceY, InductanceY, MaxCurrentY, IndL0HzY, IndL10HzY, IndL20HzY, IndL30HzY, IndL40HzY, IndL50HzY),
                Z = NewAxis(CoilConstantZ, ResistanceZ, InductanceZ, MaxCurrentZ, IndL0HzZ, IndL10HzZ, IndL20HzZ, IndL30HzZ, IndL40HzZ, IndL50HzZ)
            },
            Power = new PowerParameters
            {
                X = new PowerAxisParameters { MaxOutputCurrent = MaxOutputCurrentX, MaxOutputVoltage = MaxOutputVoltageX, Gain = GainX, OutputResistance = OutputResistanceX },
                Y = new PowerAxisParameters { MaxOutputCurrent = MaxOutputCurrentY, MaxOutputVoltage = MaxOutputVoltageY, Gain = GainY, OutputResistance = OutputResistanceY },
                Z = new PowerAxisParameters { MaxOutputCurrent = MaxOutputCurrentZ, MaxOutputVoltage = MaxOutputVoltageZ, Gain = GainZ, OutputResistance = OutputResistanceZ }
            },
            Communication = new CommunicationParameters
            {
                PortName = PortName,
                BaudRate = BaudRate,
                DataBits = DataBits,
                StopBits = StopBits == 2 ? System.IO.Ports.StopBits.Two : System.IO.Ports.StopBits.One,
                Parity = Parity switch { "Odd" => System.IO.Ports.Parity.Odd, "Even" => System.IO.Ports.Parity.Even, _ => System.IO.Ports.Parity.None }
            },
            RefreshFrequency = RefreshFrequency
        };
        _configService.Save(settings);
        ApplyToRuntimeSettings(settings);
    }

    /// <summary>
    /// 将新配置同步到 DI 中共享的运行时配置对象，使保存后立即生效，无需重启软件。
    /// </summary>
    private void ApplyToRuntimeSettings(SystemSettings settings)
    {
        _runtimeSettings.Device = settings.Device;
        _runtimeSettings.Power = settings.Power;
        _runtimeSettings.Communication = settings.Communication;
        _runtimeSettings.RefreshFrequency = settings.RefreshFrequency;
    }

    /// <summary>
    /// 从 settings.xml 加载配置并展平到各个属性，触发 UI 绑定更新。
    /// </summary>
    private void LoadFromSettings()
    {
        var s = _configService.Load();
        CoilConstantX = s.Device.X.CoilConstant; CoilConstantY = s.Device.Y.CoilConstant; CoilConstantZ = s.Device.Z.CoilConstant;
        ResistanceX = s.Device.X.Resistance; ResistanceY = s.Device.Y.Resistance; ResistanceZ = s.Device.Z.Resistance;
        InductanceX = s.Device.X.Inductance; InductanceY = s.Device.Y.Inductance; InductanceZ = s.Device.Z.Inductance;
        MaxCurrentX = s.Device.X.MaxCurrent; MaxCurrentY = s.Device.Y.MaxCurrent; MaxCurrentZ = s.Device.Z.MaxCurrent;

        // 加载电感补偿表
        foreach (var axis in new[] { (s.Device.X, "X"), (s.Device.Y, "Y"), (s.Device.Z, "Z") })
            LoadInductanceTable(axis.Item1, axis.Item2);

        MaxOutputCurrentX = s.Power.X.MaxOutputCurrent; MaxOutputCurrentY = s.Power.Y.MaxOutputCurrent; MaxOutputCurrentZ = s.Power.Z.MaxOutputCurrent;
        MaxOutputVoltageX = s.Power.X.MaxOutputVoltage; MaxOutputVoltageY = s.Power.Y.MaxOutputVoltage; MaxOutputVoltageZ = s.Power.Z.MaxOutputVoltage;
        GainX = s.Power.X.Gain; GainY = s.Power.Y.Gain; GainZ = s.Power.Z.Gain;
        OutputResistanceX = s.Power.X.OutputResistance; OutputResistanceY = s.Power.Y.OutputResistance; OutputResistanceZ = s.Power.Z.OutputResistance;

        PortName = s.Communication.PortName; BaudRate = s.Communication.BaudRate; DataBits = s.Communication.DataBits;
        StopBits = s.Communication.StopBits == System.IO.Ports.StopBits.Two ? 2 : 1;
        Parity = s.Communication.Parity.ToString();
        RefreshFrequency = s.RefreshFrequency;
    }

    /// <summary>
    /// 创建 AxisParameters 并填充电感补偿表。
    /// 仅加入电感值 > 0 的数据点，表为空时自动回退到固定 Inductance。
    /// </summary>
    private static AxisParameters NewAxis(double k, double r, double l, double imax,
        double l0, double l10, double l20, double l30, double l40, double l50)
    {
        var axis = new AxisParameters
        {
            CoilConstant = k,
            Resistance = r,
            Inductance = l,
            MaxCurrent = imax
        };
        var table = new List<InductancePoint>();
        var freqs = InductanceFreqPoints;
        var vals = new[] { l0, l10, l20, l30, l40, l50 };
        for (int i = 0; i < freqs.Length; i++)
        {
            if (vals[i] > 0)
                table.Add(new InductancePoint { Frequency = freqs[i], Inductance = vals[i] });
        }
        if (table.Count > 0) axis.InductanceTable = table;
        return axis;
    }

    /// <summary>
    /// 从 AxisParameters.InductanceTable 加载数据点到 UI 属性。
    /// </summary>
    private void LoadInductanceTable(AxisParameters axis, string axisName)
    {
        // 先清零
        SetInductanceValue(axisName, 0, 0); SetInductanceValue(axisName, 10, 0); SetInductanceValue(axisName, 20, 0);
        SetInductanceValue(axisName, 30, 0); SetInductanceValue(axisName, 40, 0); SetInductanceValue(axisName, 50, 0);

        if (axis.InductanceTable is not { Count: > 0 }) return;

        foreach (var pt in axis.InductanceTable)
            SetInductanceValue(axisName, pt.Frequency, pt.Inductance);
    }

    private void SetInductanceValue(string axis, double freq, double value)
    {
        switch ((axis, freq))
        {
            case ("X", 0): IndL0HzX = value; break;   case ("X", 10): IndL10HzX = value; break;
            case ("X", 20): IndL20HzX = value; break; case ("X", 30): IndL30HzX = value; break;
            case ("X", 40): IndL40HzX = value; break; case ("X", 50): IndL50HzX = value; break;
            case ("Y", 0): IndL0HzY = value; break;   case ("Y", 10): IndL10HzY = value; break;
            case ("Y", 20): IndL20HzY = value; break; case ("Y", 30): IndL30HzY = value; break;
            case ("Y", 40): IndL40HzY = value; break; case ("Y", 50): IndL50HzY = value; break;
            case ("Z", 0): IndL0HzZ = value; break;   case ("Z", 10): IndL10HzZ = value; break;
            case ("Z", 20): IndL20HzZ = value; break; case ("Z", 30): IndL30HzZ = value; break;
            case ("Z", 40): IndL40HzZ = value; break; case ("Z", 50): IndL50HzZ = value; break;
        }
    }
}
