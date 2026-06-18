using System.IO;
using System.IO.Ports;
using System.Xml.Linq;
using MagneticDrive.Models;

namespace MagneticDrive.Services;

/// <summary>
/// 系统配置服务实现。
/// 使用 XML 格式持久化配置，与原始 WinForms 版本的 settings.xml 格式保持兼容。
/// 元素命名保持与旧版一致（如 "Fangda_X" 为拼音命名），确保向后兼容。
/// </summary>
public sealed class ConfigurationService : IConfigurationService
{
    private readonly string _settingsPath;

    public ConfigurationService(string basePath)
    {
        _settingsPath = Path.Combine(basePath, "settings.xml");
    }

    public SystemSettings Load()
    {
        if (!File.Exists(_settingsPath))
            return new SystemSettings();

        var xml = XElement.Load(_settingsPath);
        var settings = new SystemSettings();

        // 线圈装置参数
        settings.Device.X.CoilConstant = GetDouble(xml, "DeviceParameters", "CoilConstant_X");
        settings.Device.X.Resistance = GetDouble(xml, "DeviceParameters", "R_X");
        settings.Device.X.Inductance = GetDouble(xml, "DeviceParameters", "L_X");
        settings.Device.X.MaxCurrent = GetDouble(xml, "DeviceParameters", "MaxCurrent_X");
        settings.Device.X.InductanceTable = LoadInductanceTable(xml, "DeviceParameters", "LTable_X");

        settings.Device.Y.CoilConstant = GetDouble(xml, "DeviceParameters", "CoilConstant_Y");
        settings.Device.Y.Resistance = GetDouble(xml, "DeviceParameters", "R_Y");
        settings.Device.Y.Inductance = GetDouble(xml, "DeviceParameters", "L_Y");
        settings.Device.Y.MaxCurrent = GetDouble(xml, "DeviceParameters", "MaxCurrent_Y");
        settings.Device.Y.InductanceTable = LoadInductanceTable(xml, "DeviceParameters", "LTable_Y");

        settings.Device.Z.CoilConstant = GetDouble(xml, "DeviceParameters", "CoilConstant_Z");
        settings.Device.Z.Resistance = GetDouble(xml, "DeviceParameters", "R_Z");
        settings.Device.Z.Inductance = GetDouble(xml, "DeviceParameters", "L_Z");
        settings.Device.Z.MaxCurrent = GetDouble(xml, "DeviceParameters", "MaxCurrent_Z");
        settings.Device.Z.InductanceTable = LoadInductanceTable(xml, "DeviceParameters", "LTable_Z");

        // 功放参数 — "Fangda" 为旧版拼音命名，保持兼容
        settings.Power.X.MaxOutputCurrent = GetDouble(xml, "PowerParameters", "MaximumOutputCurrent_X");
        settings.Power.X.MaxOutputVoltage = GetDouble(xml, "PowerParameters", "MaximumOutputVoltage_X");
        settings.Power.X.Gain = GetDouble(xml, "PowerParameters", "Fangda_X");
        settings.Power.X.OutputResistance = GetDouble(xml, "PowerParameters", "OutputR_X");

        settings.Power.Y.MaxOutputCurrent = GetDouble(xml, "PowerParameters", "MaximumOutputCurrent_Y");
        settings.Power.Y.MaxOutputVoltage = GetDouble(xml, "PowerParameters", "MaximumOutputVoltage_Y");
        settings.Power.Y.Gain = GetDouble(xml, "PowerParameters", "Fangda_Y");
        settings.Power.Y.OutputResistance = GetDouble(xml, "PowerParameters", "OutputR_Y");

        settings.Power.Z.MaxOutputCurrent = GetDouble(xml, "PowerParameters", "MaximumOutputCurrent_Z");
        settings.Power.Z.MaxOutputVoltage = GetDouble(xml, "PowerParameters", "MaximumOutputVoltage_Z");
        settings.Power.Z.Gain = GetDouble(xml, "PowerParameters", "Fangda_Z");
        settings.Power.Z.OutputResistance = GetDouble(xml, "PowerParameters", "OutputR_Z");

        // 串口通信参数
        settings.Communication.PortName = GetString(xml, "CommunicationParameters1", "PortName") ?? "COM1";
        settings.Communication.BaudRate = (int)GetDouble(xml, "CommunicationParameters1", "BaudRate", 115200);
        settings.Communication.DataBits = (int)GetDouble(xml, "CommunicationParameters1", "DataBits", 8);
        var stopBitsVal = GetDouble(xml, "CommunicationParameters1", "StopBits", 1);
        settings.Communication.StopBits = stopBitsVal switch { 2 => StopBits.Two, _ => StopBits.One };
        var parityStr = GetString(xml, "CommunicationParameters1", "Parity");
        settings.Communication.Parity = parityStr switch
        {
            "Odd" => Parity.Odd,
            "Even" => Parity.Even,
            _ => Parity.None
        };

        settings.RefreshFrequency = GetDouble(xml, "UserParameters", "RefreshFrequency", 1.0);

        MigrateLegacyElectricalSettings(settings);

        return settings;
    }

    public void Save(SystemSettings settings)
    {
        var deviceNode = new XElement("DeviceParameters",
            new XElement("CoilConstant_X", settings.Device.X.CoilConstant),
            new XElement("R_X", settings.Device.X.Resistance),
            new XElement("L_X", settings.Device.X.Inductance),
            new XElement("MaxCurrent_X", settings.Device.X.MaxCurrent),
            SaveInductanceTable("LTable_X", settings.Device.X.InductanceTable),
            new XElement("CoilConstant_Y", settings.Device.Y.CoilConstant),
            new XElement("R_Y", settings.Device.Y.Resistance),
            new XElement("L_Y", settings.Device.Y.Inductance),
            new XElement("MaxCurrent_Y", settings.Device.Y.MaxCurrent),
            SaveInductanceTable("LTable_Y", settings.Device.Y.InductanceTable),
            new XElement("CoilConstant_Z", settings.Device.Z.CoilConstant),
            new XElement("R_Z", settings.Device.Z.Resistance),
            new XElement("L_Z", settings.Device.Z.Inductance),
            new XElement("MaxCurrent_Z", settings.Device.Z.MaxCurrent),
            SaveInductanceTable("LTable_Z", settings.Device.Z.InductanceTable));

        var xml = new XElement("Settings",
            deviceNode,
            new XElement("PowerParameters",
                new XElement("MaximumOutputCurrent_X", settings.Power.X.MaxOutputCurrent),
                new XElement("MaximumOutputVoltage_X", settings.Power.X.MaxOutputVoltage),
                new XElement("Fangda_X", settings.Power.X.Gain),
                new XElement("OutputR_X", settings.Power.X.OutputResistance),
                new XElement("MaximumOutputCurrent_Y", settings.Power.Y.MaxOutputCurrent),
                new XElement("MaximumOutputVoltage_Y", settings.Power.Y.MaxOutputVoltage),
                new XElement("Fangda_Y", settings.Power.Y.Gain),
                new XElement("OutputR_Y", settings.Power.Y.OutputResistance),
                new XElement("MaximumOutputCurrent_Z", settings.Power.Z.MaxOutputCurrent),
                new XElement("MaximumOutputVoltage_Z", settings.Power.Z.MaxOutputVoltage),
                new XElement("Fangda_Z", settings.Power.Z.Gain),
                new XElement("OutputR_Z", settings.Power.Z.OutputResistance)),
            new XElement("CommunicationParameters1",
                new XElement("PortName", settings.Communication.PortName),
                new XElement("BaudRate", settings.Communication.BaudRate),
                new XElement("DataBits", settings.Communication.DataBits),
                new XElement("StopBits", settings.Communication.StopBits == StopBits.Two ? 2 : 1),
                new XElement("Parity", settings.Communication.Parity.ToString())),
            new XElement("UserParameters",
                new XElement("RefreshFrequency", settings.RefreshFrequency)));

        xml.Save(_settingsPath);
    }

    private static double GetDouble(XElement root, string section, string key, double defaultValue = 0)
    {
        var value = GetString(root, section, key);
        return double.TryParse(value, out var result) ? result : defaultValue;
    }

    private static string? GetString(XElement root, string section, string key)
    {
        return root.Element(section)?.Element(key)?.Value;
    }

    private static XElement SaveInductanceTable(string elementName, List<InductancePoint>? table)
    {
        var el = new XElement(elementName);
        if (table is { Count: > 0 })
        {
            foreach (var pt in table.OrderBy(p => p.Frequency))
                el.Add(new XElement("P", new XAttribute("F", pt.Frequency), new XAttribute("L", pt.Inductance)));
        }
        return el;
    }

    private static List<InductancePoint> LoadInductanceTable(XElement root, string section, string elementName)
    {
        var table = new List<InductancePoint>();
        var container = root.Element(section)?.Element(elementName);
        if (container is null) return table;

        foreach (var pt in container.Elements("P"))
        {
            var fStr = pt.Attribute("F")?.Value;
            var lStr = pt.Attribute("L")?.Value;
            if (double.TryParse(fStr, out var f) && double.TryParse(lStr, out var l) && l > 0)
                table.Add(new InductancePoint { Frequency = f, Inductance = l });
        }
        return table;
    }

    private static void MigrateLegacyElectricalSettings(SystemSettings settings)
    {
        if (LooksLikeLegacyDemoSettings(settings))
        {
            var communication = settings.Communication;
            var refreshFrequency = settings.RefreshFrequency;
            var defaults = new SystemSettings();

            settings.Device = defaults.Device;
            settings.Power = defaults.Power;
            settings.Communication = communication;
            settings.RefreshFrequency = refreshFrequency;
            return;
        }

        MigrateLegacyInductanceUnit(settings.Device.X);
        MigrateLegacyInductanceUnit(settings.Device.Y);
        MigrateLegacyInductanceUnit(settings.Device.Z);
    }

    private static bool LooksLikeLegacyDemoSettings(SystemSettings settings)
    {
        return IsClose(settings.Device.X.CoilConstant, 2.5) &&
               IsClose(settings.Device.Y.CoilConstant, 2.4) &&
               IsClose(settings.Device.Z.CoilConstant, 2.2) &&
               IsClose(settings.Device.X.Inductance, 5.0) &&
               IsClose(settings.Device.Y.Inductance, 5.5) &&
               IsClose(settings.Device.Z.Inductance, 6.0) &&
               IsClose(settings.Power.X.Gain, 10.0) &&
               IsClose(settings.Power.Y.Gain, 10.0) &&
               IsClose(settings.Power.Z.Gain, 10.0);
    }

    private static void MigrateLegacyInductanceUnit(AxisParameters axis)
    {
        if (axis.Inductance > 2.0)
            axis.Inductance /= 1000.0;

        if (axis.InductanceTable is not { Count: > 0 })
            return;

        foreach (var point in axis.InductanceTable.Where(point => point.Inductance > 2.0))
            point.Inductance /= 1000.0;
    }

    private static bool IsClose(double actual, double expected)
    {
        return Math.Abs(actual - expected) < 0.000001;
    }
}
