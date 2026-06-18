using FluentAssertions;
using MagneticDrive.Models;
using MagneticDrive.Services;
using MagneticDrive.ViewModels;
using Moq;
using System.IO;

namespace MagneticDrive.Tests;

public class SettingsViewModelTests
{
    [Fact]
    public void Save_UpdatesSharedRuntimeSettingsImmediately()
    {
        var loaded = new SystemSettings();
        var runtime = new SystemSettings();
        var config = new Mock<IConfigurationService>();
        config.Setup(c => c.Load()).Returns(loaded);

        var vm = new SettingsViewModel(config.Object, runtime)
        {
            PortName = "COM10",
            BaudRate = 115200,
            DataBits = 8,
            StopBits = 1,
            Parity = "None",
            CoilConstantX = 2.5,
            ResistanceX = 1.5,
            InductanceX = 5.0,
            MaxCurrentX = 4.0,
            IndL10HzX = 5.1
        };

        vm.SaveCommand.Execute(null);

        runtime.Communication.PortName.Should().Be("COM10");
        runtime.Device.X.CoilConstant.Should().Be(2.5);
        runtime.Device.X.InductanceTable.Should().Contain(p => p.Frequency == 10 && p.Inductance == 5.1);
        config.Verify(c => c.Save(It.IsAny<SystemSettings>()), Times.Once);
    }

    [Fact]
    public void ConfigurationService_Load_MigratesLegacyDemoSettingsToCustomerDefaults()
    {
        var tempPath = Directory.CreateTempSubdirectory("magneticdrive-settings-test").FullName;
        try
        {
            File.WriteAllText(Path.Combine(tempPath, "settings.xml"), """
                <?xml version="1.0" encoding="utf-8"?>
                <Settings>
                  <DeviceParameters>
                    <CoilConstant_X>2.5</CoilConstant_X><R_X>1.5</R_X><L_X>5</L_X><MaxCurrent_X>4</MaxCurrent_X><LTable_X><P F="10" L="5.1" /></LTable_X>
                    <CoilConstant_Y>2.4</CoilConstant_Y><R_Y>1.6</R_Y><L_Y>5.5</L_Y><MaxCurrent_Y>4</MaxCurrent_Y><LTable_Y><P F="10" L="5.6" /></LTable_Y>
                    <CoilConstant_Z>2.2</CoilConstant_Z><R_Z>1.8</R_Z><L_Z>6</L_Z><MaxCurrent_Z>3.5</MaxCurrent_Z><LTable_Z><P F="10" L="6.1" /></LTable_Z>
                  </DeviceParameters>
                  <PowerParameters>
                    <MaximumOutputCurrent_X>5</MaximumOutputCurrent_X><MaximumOutputVoltage_X>80</MaximumOutputVoltage_X><Fangda_X>10</Fangda_X><OutputR_X>0.2</OutputR_X>
                    <MaximumOutputCurrent_Y>5</MaximumOutputCurrent_Y><MaximumOutputVoltage_Y>80</MaximumOutputVoltage_Y><Fangda_Y>10</Fangda_Y><OutputR_Y>0.2</OutputR_Y>
                    <MaximumOutputCurrent_Z>4</MaximumOutputCurrent_Z><MaximumOutputVoltage_Z>70</MaximumOutputVoltage_Z><Fangda_Z>10</Fangda_Z><OutputR_Z>0.25</OutputR_Z>
                  </PowerParameters>
                  <CommunicationParameters1><PortName>COM8</PortName><BaudRate>115200</BaudRate><DataBits>8</DataBits><StopBits>1</StopBits><Parity>None</Parity></CommunicationParameters1>
                  <UserParameters><RefreshFrequency>1</RefreshFrequency></UserParameters>
                </Settings>
                """);

            var settings = new ConfigurationService(tempPath).Load();

            settings.Device.X.CoilConstant.Should().Be(21.22);
            settings.Device.X.Inductance.Should().Be(0.40);
            settings.Device.Z.Inductance.Should().Be(0.51);
            settings.Power.X.Gain.Should().Be(20);
            settings.Communication.PortName.Should().Be("COM8");
        }
        finally
        {
            Directory.Delete(tempPath, recursive: true);
        }
    }

    [Fact]
    public void ConfigurationService_Load_MigratesLegacyMillihenryInductance()
    {
        var tempPath = Directory.CreateTempSubdirectory("magneticdrive-settings-test").FullName;
        try
        {
            File.WriteAllText(Path.Combine(tempPath, "settings.xml"), """
                <?xml version="1.0" encoding="utf-8"?>
                <Settings>
                  <DeviceParameters>
                    <CoilConstant_X>10</CoilConstant_X><R_X>1</R_X><L_X>400</L_X><MaxCurrent_X>1</MaxCurrent_X><LTable_X><P F="10" L="400" /></LTable_X>
                    <CoilConstant_Y>11</CoilConstant_Y><R_Y>1</R_Y><L_Y>300</L_Y><MaxCurrent_Y>1</MaxCurrent_Y><LTable_Y />
                    <CoilConstant_Z>12</CoilConstant_Z><R_Z>1</R_Z><L_Z>0.5</L_Z><MaxCurrent_Z>1</MaxCurrent_Z><LTable_Z><P F="10" L="0.5" /></LTable_Z>
                  </DeviceParameters>
                  <PowerParameters>
                    <MaximumOutputCurrent_X>1</MaximumOutputCurrent_X><MaximumOutputVoltage_X>200</MaximumOutputVoltage_X><Fangda_X>20</Fangda_X><OutputR_X>25</OutputR_X>
                    <MaximumOutputCurrent_Y>1</MaximumOutputCurrent_Y><MaximumOutputVoltage_Y>200</MaximumOutputVoltage_Y><Fangda_Y>20</Fangda_Y><OutputR_Y>25</OutputR_Y>
                    <MaximumOutputCurrent_Z>1</MaximumOutputCurrent_Z><MaximumOutputVoltage_Z>200</MaximumOutputVoltage_Z><Fangda_Z>20</Fangda_Z><OutputR_Z>0</OutputR_Z>
                  </PowerParameters>
                </Settings>
                """);

            var settings = new ConfigurationService(tempPath).Load();

            settings.Device.X.Inductance.Should().Be(0.4);
            settings.Device.X.InductanceTable.Single().Inductance.Should().Be(0.4);
            settings.Device.Y.Inductance.Should().Be(0.3);
            settings.Device.Z.Inductance.Should().Be(0.5);
        }
        finally
        {
            Directory.Delete(tempPath, recursive: true);
        }
    }
}
