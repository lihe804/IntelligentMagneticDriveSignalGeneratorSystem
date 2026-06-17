using FluentAssertions;
using MagneticDrive.Services;

namespace MagneticDrive.Tests;

public class PhysicsServiceTests
{
    [Fact]
    public void MagneticFieldToSignalVoltage_DcCase_ReturnsExpected()
    {
        // f=0, omegaL=0, Vpp = 2 * Bp * R / (k * G)
        double result = PhysicsService.MagneticFieldToSignalVoltage(
            targetFieldPeak_mT: 10,
            coilConstant_mTPerA: 5,
            totalResistance_Ohm: 2,
            inductance_mH: 0,
            amplifierGain: 4,
            frequency_Hz: 0);

        // current = 10 / 5 = 2 A, coilVoltagePeak = 2 * 2 = 4 V, Vpp = 2 * 4 / 4 = 2 V.
        result.Should().BeApproximately(2.0, 0.001);
    }

    [Fact]
    public void MagneticFieldToSignalVoltage_WithFrequency_IncludesInductance()
    {
        double result = PhysicsService.MagneticFieldToSignalVoltage(
            targetFieldPeak_mT: 10,
            coilConstant_mTPerA: 5,
            totalResistance_Ohm: 2,
            inductance_mH: 10,
            amplifierGain: 4,
            frequency_Hz: 50);

        // current = 2 A, omegaL = 2*pi*50*10/1000 = 3.1416 Ohm.
        // Z = sqrt(4 + 9.8696) = 3.72419 Ohm, Vpp = 2 * 2 * 3.72419 / 4 = 3.72419 V.
        result.Should().BeApproximately(3.72419, 0.00001);
    }

    [Fact]
    public void MagneticFieldToSignalVoltage_ThrowsOnZeroCoilConstant()
    {
        var act = () => PhysicsService.MagneticFieldToSignalVoltage(10, 0, 2, 10, 4, 50);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MagneticFieldToSignalVoltage_ThrowsOnZeroGain()
    {
        var act = () => PhysicsService.MagneticFieldToSignalVoltage(10, 5, 2, 10, 0, 50);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MagneticFieldToDcVoltage_ReturnsExpected()
    {
        double result = PhysicsService.MagneticFieldToDcVoltage(
            targetField_mT: 5,
            coilConstant_mTPerA: 2.5,
            totalResistance_Ohm: 3,
            amplifierGain: 10);

        // Vdc = 5 * 3 / (2.5 * 10) = 0.6 V.
        result.Should().BeApproximately(0.6, 0.001);
    }

    [Fact]
    public void MagneticFieldToDcVoltage_ThrowsOnZeroCoilConstant()
    {
        var act = () => PhysicsService.MagneticFieldToDcVoltage(10, 0, 2, 4);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CalculateMaxFrequency_ZeroInductance_ReturnsInfinity()
    {
        double result = PhysicsService.CalculateMaxFrequency(10, 5, 2, 0, 100, 4);
        result.Should().Be(double.PositiveInfinity);
    }

    [Fact]
    public void CalculateMaxFrequency_InsufficientVoltage_Throws()
    {
        // dcCoilVoltage = (10 / 5) * 2 = 4 V, which exceeds the 3 V output limit.
        var act = () => PhysicsService.CalculateMaxFrequency(10, 5, 2, 10, 3, 4);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CalculateMaxFrequency_UsesAmplifierOutputVoltageLimit()
    {
        double result = PhysicsService.CalculateMaxFrequency(10, 5, 2, 10, 100, 4);

        // Z_max = 100 * 5 / (2 * 10) = 25 Ohm.
        // f = sqrt(25^2 - 2^2) / (2*pi*0.01) ~= 396.612 Hz.
        // Gain is intentionally not multiplied here because 100 V is the amplifier output limit.
        result.Should().BeApproximately(396.612, 0.001);
    }
}
