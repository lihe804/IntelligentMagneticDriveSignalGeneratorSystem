using FluentAssertions;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.Tests;

public class PhysicsServiceTests
{
    [Fact]
    public void Calculate_XAxisExcelSample_ReturnsExpectedValues()
    {
        var result = PhysicsService.Calculate(new MagneticCalculationInput
        {
            Axis = Axis.X,
            CoilResistanceOhm = 11.41,
            AmplifierOutputResistanceOhm = 25,
            InductanceH = 0.4,
            FrequencyHz = 10,
            CoilConstantMtPerA = 21.22,
            TargetMagneticFieldPeakMt = 20,
            AmplifierGain = 20,
            AmplifierMaxOutputVpp = 200,
            MaxCurrentPeakA = 1
        });

        result.InductiveReactanceOhm.Should().BeApproximately(25.120000000, 0.0001);
        result.ImpedanceMagnitudeOhm.Should().BeApproximately(44.234630099, 0.0001);
        result.PhaseAngleDegree.Should().BeApproximately(34.616165676, 0.0001);
        result.SignalGeneratorVoltageVpp.Should().BeApproximately(4.169145155, 0.0001);
        result.AmplifierOutputVoltageVpp.Should().BeApproximately(83.382903108, 0.0001);
        result.CurrentPeakToPeakA.Should().BeApproximately(1.885014138, 0.0001);
        result.CurrentPeakA.Should().BeApproximately(0.942507069, 0.0001);
        result.CurrentRmsA.Should().BeApproximately(0.666453140, 0.0001);
        result.MagneticFieldRmsMt.Should().BeApproximately(14.142135624, 0.0001);
        result.IsOverload.Should().BeFalse();
    }

    [Fact]
    public void Calculate_YAxisExcelSample_ReturnsExpectedValues()
    {
        var result = PhysicsService.Calculate(new MagneticCalculationInput
        {
            Axis = Axis.Y,
            CoilResistanceOhm = 11.41,
            AmplifierOutputResistanceOhm = 25,
            InductanceH = 0.4,
            FrequencyHz = 10,
            CoilConstantMtPerA = 21.22,
            TargetMagneticFieldPeakMt = 10,
            AmplifierGain = 20,
            AmplifierMaxOutputVpp = 200,
            MaxCurrentPeakA = 1
        });

        result.SignalGeneratorVoltageVpp.Should().BeApproximately(2.084572578, 0.0001);
        result.AmplifierOutputVoltageVpp.Should().BeApproximately(41.691451554, 0.0001);
        result.CurrentPeakA.Should().BeApproximately(0.471253534, 0.0001);
        result.CurrentRmsA.Should().BeApproximately(0.333226570, 0.0001);
        result.MagneticFieldRmsMt.Should().BeApproximately(7.071067812, 0.0001);
        result.IsOverload.Should().BeFalse();
    }

    [Fact]
    public void Calculate_ZAxisExcelSample_ReturnsExpectedValues()
    {
        var result = PhysicsService.Calculate(new MagneticCalculationInput
        {
            Axis = Axis.Z,
            CoilResistanceOhm = 51.34,
            AmplifierOutputResistanceOhm = 0,
            InductanceH = 0.51,
            FrequencyHz = 10,
            CoilConstantMtPerA = 22.46,
            TargetMagneticFieldPeakMt = 10,
            AmplifierGain = 20,
            AmplifierMaxOutputVpp = 200,
            MaxCurrentPeakA = 1
        });

        result.InductiveReactanceOhm.Should().BeApproximately(32.028000000, 0.0001);
        result.ImpedanceMagnitudeOhm.Should().BeApproximately(60.511060014, 0.0001);
        result.PhaseAngleDegree.Should().BeApproximately(31.970657044, 0.0001);
        result.SignalGeneratorVoltageVpp.Should().BeApproximately(2.694170081, 0.0001);
        result.AmplifierOutputVoltageVpp.Should().BeApproximately(53.883401615, 0.0001);
        result.CurrentPeakA.Should().BeApproximately(0.445235975, 0.0001);
        result.CurrentRmsA.Should().BeApproximately(0.314829377, 0.0001);
        result.MagneticFieldRmsMt.Should().BeApproximately(7.071067812, 0.0001);
        result.IsOverload.Should().BeFalse();
    }

    [Fact]
    public void MagneticFieldToSignalVoltage_UsesInductanceInHenry()
    {
        double result = PhysicsService.MagneticFieldToSignalVoltage(
            targetFieldPeak_mT: 10,
            coilConstant_mTPerA: 5,
            totalResistance_Ohm: 2,
            inductanceH: 0.01,
            amplifierGain: 4,
            frequency_Hz: 50);

        result.Should().BeApproximately(3.72285, 0.00001);
    }

    [Theory]
    [InlineData(20, 21.22, 36.41, 0.22, 64.885530920)]
    [InlineData(10, 21.22, 36.41, 0.24, 124.769311686)]
    [InlineData(10, 22.46, 51.34, 0.28, 111.856466172)]
    public void CalculateMaxFrequencyByExcelRule_ReturnsExpected(
        double bp,
        double k,
        double resistance,
        double minInductance,
        double expected)
    {
        double? result = PhysicsService.CalculateMaxFrequencyByExcelRule(bp, k, resistance, minInductance);

        result.Should().NotBeNull();
        result!.Value.Should().BeApproximately(expected, 0.0001);
    }

    [Fact]
    public void CalculateMaxFrequencyByExcelRule_ReturnsNullWhenVoltageCannotReachTarget()
    {
        double? result = PhysicsService.CalculateMaxFrequencyByExcelRule(100, 1, 100, 0.1);

        result.Should().BeNull();
    }

    [Fact]
    public void MagneticFieldToDcVoltage_ReturnsExpected()
    {
        double result = PhysicsService.MagneticFieldToDcVoltage(
            targetField_mT: 5,
            coilConstant_mTPerA: 2.5,
            totalResistance_Ohm: 3,
            amplifierGain: 10);

        result.Should().BeApproximately(0.6, 0.001);
    }
}
