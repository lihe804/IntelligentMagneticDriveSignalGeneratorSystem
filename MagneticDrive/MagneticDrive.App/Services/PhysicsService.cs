using MagneticDrive.Models;

namespace MagneticDrive.Services;

/// <summary>
/// 物理计算服务：磁场强度与信号发生器输出换算。客户 Excel 的线圈电感单位为 H。
/// </summary>
public static class PhysicsService
{
    private const double ExcelPiApproximation = 3.14;

    /// <summary>
    /// 正弦交流模式：目标磁场峰值 Bp -> FY8300 峰峰值电压 Vpp。
    /// </summary>
    public static double MagneticFieldToSignalVoltage(
        double targetFieldPeak_mT,
        double coilConstant_mTPerA,
        double totalResistance_Ohm,
        double inductanceH,
        double amplifierGain,
        double frequency_Hz)
    {
        if (coilConstant_mTPerA <= 0.0 || amplifierGain <= 0.0)
            throw new ArgumentException("线圈常数和放大倍数必须大于零");

        double currentPeak = targetFieldPeak_mT / coilConstant_mTPerA;
        double inductiveReactance = CalculateExcelInductiveReactance(frequency_Hz, inductanceH);
        double impedance = Math.Sqrt(totalResistance_Ohm * totalResistance_Ohm + inductiveReactance * inductiveReactance);

        return 2.0 * currentPeak * impedance / amplifierGain;
    }

    public static MagneticCalculationResult Calculate(MagneticCalculationInput input)
    {
        if (input.CoilConstantMtPerA <= 0.0 || input.AmplifierGain <= 0.0)
            throw new ArgumentException("线圈常数和放大倍数必须大于零");

        double totalResistance = input.CoilResistanceOhm + input.AmplifierOutputResistanceOhm;
        double inductiveReactance = CalculateExcelInductiveReactance(input.FrequencyHz, input.InductanceH);
        double impedance = Math.Sqrt(totalResistance * totalResistance + inductiveReactance * inductiveReactance);
        double phaseAngle = totalResistance == 0.0
            ? 90.0
            : Math.Atan((2 * Math.PI * input.FrequencyHz * input.InductanceH) / totalResistance) * 180.0 / Math.PI;

        double magneticFieldRms = input.TargetMagneticFieldPeakMt / Math.Sqrt(2.0);
        double currentRms = magneticFieldRms / input.CoilConstantMtPerA;
        double currentPeak = currentRms * Math.Sqrt(2.0);
        double currentPeakToPeak = currentPeak * 2.0;
        double amplifierOutputVpp = currentPeakToPeak * impedance;
        double signalGeneratorVpp = amplifierOutputVpp / input.AmplifierGain;
        bool voltageOverload = amplifierOutputVpp > input.AmplifierMaxOutputVpp;
        bool currentOverload = currentPeak > input.MaxCurrentPeakA;

        string? warning = null;
        if (voltageOverload || currentOverload)
        {
            var warnings = new List<string>();
            if (voltageOverload)
                warnings.Add($"功放输出电压峰峰值 {amplifierOutputVpp:F2} Vpp > {input.AmplifierMaxOutputVpp:F0} Vpp");
            if (currentOverload)
                warnings.Add($"电流峰值 {currentPeak:F2} A > {input.MaxCurrentPeakA:F0} A");
            warning = string.Join(Environment.NewLine, warnings);
        }

        return new MagneticCalculationResult
        {
            Axis = input.Axis,
            TotalResistanceOhm = totalResistance,
            InductiveReactanceOhm = inductiveReactance,
            ImpedanceMagnitudeOhm = impedance,
            PhaseAngleDegree = phaseAngle,
            SignalGeneratorVoltageVpp = signalGeneratorVpp,
            AmplifierOutputVoltageVpp = amplifierOutputVpp,
            CurrentPeakToPeakA = currentPeakToPeak,
            CurrentPeakA = currentPeak,
            CurrentRmsA = currentRms,
            CoilConstantMtPerA = input.CoilConstantMtPerA,
            MagneticFieldRmsMt = magneticFieldRms,
            MagneticFieldPeakMt = input.TargetMagneticFieldPeakMt,
            IsVoltageOverload = voltageOverload,
            IsCurrentOverload = currentOverload,
            WarningMessage = warning
        };
    }

    /// <summary>
    /// 直流模式：目标磁场 B -> FY8300 直流偏置电压 Vdc。
    /// </summary>
    public static double MagneticFieldToDcVoltage(
        double targetField_mT,
        double coilConstant_mTPerA,
        double totalResistance_Ohm,
        double amplifierGain)
    {
        if (coilConstant_mTPerA <= 0.0 || amplifierGain <= 0.0)
            throw new ArgumentException("线圈常数和放大倍数必须大于零");

        return targetField_mT * totalResistance_Ohm / (coilConstant_mTPerA * amplifierGain);
    }

    /// <summary>
    /// 兼容旧调用的最大频率计算。电感参数单位为 H。
    /// </summary>
    public static double CalculateMaxFrequency(
        double targetFieldPeak_mT,
        double coilConstant_mTPerA,
        double totalResistance_Ohm,
        double inductanceH,
        double amplifierMaxOutputVpp,
        double amplifierGain)
    {
        if (inductanceH == 0)
            return double.PositiveInfinity;

        return CalculateMaxFrequencyByExcelRule(
            targetFieldPeak_mT,
            coilConstant_mTPerA,
            totalResistance_Ohm,
            inductanceH,
            amplifierMaxOutputVpp) ?? 0.0;
    }

    public static double? CalculateMaxFrequencyByExcelRule(
        double targetFieldPeakMt,
        double coilConstantMtPerA,
        double totalResistanceOhm,
        double minInductanceH,
        double amplifierMaxOutputVpp = 200.0,
        double safetyFactor = 0.9)
    {
        if (targetFieldPeakMt <= 0 || coilConstantMtPerA <= 0 || minInductanceH <= 0)
            return null;

        double amplifierMaxOutputPeakV = amplifierMaxOutputVpp / 2.0;
        double maxImpedance = amplifierMaxOutputPeakV * coilConstantMtPerA / targetFieldPeakMt;
        double underSqrt = maxImpedance * maxImpedance - totalResistanceOhm * totalResistanceOhm;
        if (underSqrt <= 0)
            return null;

        return Math.Sqrt(underSqrt) / (2 * Math.PI * minInductanceH) * safetyFactor;
    }

    private static double CalculateExcelInductiveReactance(double frequencyHz, double inductanceH)
    {
        return 2 * ExcelPiApproximation * frequencyHz * inductanceH;
    }
}
