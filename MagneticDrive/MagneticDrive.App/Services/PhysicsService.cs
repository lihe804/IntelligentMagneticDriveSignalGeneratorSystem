namespace MagneticDrive.Services;

/// <summary>
/// 物理计算服务：磁场强度 ↔ 信号发生器电压换算。纯函数，无 IO 依赖。
///
/// ═══════════════════════════════════════════════════════════
///  参数约定
/// ═══════════════════════════════════════════════════════════
///   Bp      — 目标磁场峰值 (mT)。用户界面输入即为此值。
///   Brms    — 磁场有效值 (mT)。Brms = Bp / √2
///   k       — 线圈常数 (mT/A)
///   f       — 工作频率 (Hz)
///   L_mH    — 线圈电感 (mH)。代码内部转换为 H（除以 1000）
///   R_total — 总串联电阻 (Ω) = 线圈电阻 + 功放输出电阻
///   G       — 功放电压放大倍数（无量纲固定值）
///   Vpp     — FY8300 信号发生器输出峰峰值电压 (Vpp)
///
/// ═══════════════════════════════════════════════════════════
///  正弦交流励磁公式（核心公式）
/// ═══════════════════════════════════════════════════════════
///
///  线圈阻抗:  Z = √(R_total² + (2πf × L_H)²)
///
///  功放输出峰峰值:  Vout_pp = Vpp × G
///  功放输出有效值:  Vrms = Vout_pp / (2√2) = Vpp × G / (2√2)
///  线圈电流有效值:  Irms = Vrms / Z
///  磁场有效值:      Brms = k × Irms
///
///  峰值与有效值:    Bp = √2 × Brms
///
///  合并得:  Bp = k × Vpp × G / (2 × Z)
///
///  反推 Vpp:  Vpp = 2 × Bp × √(R_total² + (2πf × L_H)²) / (k × G)
///
/// ═══════════════════════════════════════════════════════════
///  直流励磁公式（f = 0，电感不参与稳态阻抗）
/// ═══════════════════════════════════════════════════════════
///
///  线圈电流:  I = Vout / R_total
///  磁场:      B = k × I
///
///  FY8300 直流输出通过偏置电压（DC offset）控制，非 Vpp。
///  反推 DC offset:  Vdc = B × R_total / (k × G)
/// </summary>
public static class PhysicsService
{
    /// <summary>
    /// 正弦交流模式：目标磁场峰值 Bp → FY8300 峰峰值电压 Vpp。
    ///
    /// 公式: Vpp = 2 × Bp × √(R_total² + (2πf × L_H)²) / (k × G)
    ///
    /// 调用方应确保传入的 R_total = 线圈电阻 + 功放输出电阻。
    /// L_mH 在方法内部转换为 H（除以 1000）。
    /// </summary>
    /// <param name="targetFieldPeak_mT">目标磁场峰值 Bp (mT)</param>
    /// <param name="coilConstant_mTPerA">线圈常数 k (mT/A)</param>
    /// <param name="totalResistance_Ohm">总串联电阻 R_total (Ω)，应为线圈电阻 + 功放输出电阻</param>
    /// <param name="inductance_mH">线圈电感 L (mH)，内部转换为 H</param>
    /// <param name="amplifierGain">功放电压放大倍数 G（无量纲）</param>
    /// <param name="frequency_Hz">工作频率 f (Hz)</param>
    /// <returns>FY8300 信号发生器应输出的峰峰值电压 Vpp</returns>
    public static double MagneticFieldToSignalVoltage(
        double targetFieldPeak_mT,
        double coilConstant_mTPerA,
        double totalResistance_Ohm,
        double inductance_mH,
        double amplifierGain,
        double frequency_Hz)
    {
        if (coilConstant_mTPerA == 0.0 || amplifierGain == 0.0)
            throw new ArgumentException("线圈常数和放大倍数不能为零");

        // I = Bp / k
        double current = targetFieldPeak_mT / coilConstant_mTPerA;

        // ωL = 2πf × L_H, L_H = L_mH / 1000
        double omegaL = 2 * Math.PI * frequency_Hz * inductance_mH / 1000.0;

        // Z = √(R_total² + (ωL)²)
        double impedance = Math.Sqrt(totalResistance_Ohm * totalResistance_Ohm + omegaL * omegaL);

        // V_coil = I × Z （线圈两端电压峰值）
        // Vpp = 2 × V_coil / G
        return 2.0 * current * impedance / amplifierGain;
    }

    /// <summary>
    /// 直流模式：目标磁场 B → FY8300 直流偏置电压 Vdc。
    ///
    /// 公式: Vdc = B × R_total / (k × G)
    ///
    /// 直流模式下电感不参与稳态阻抗，仅考虑纯电阻。
    /// FY8300 直流输出通过偏置电压（DC offset / WMO/WFO/TFO 命令）控制。
    /// </summary>
    /// <param name="targetField_mT">目标直流磁场 B (mT)</param>
    /// <param name="coilConstant_mTPerA">线圈常数 k (mT/A)</param>
    /// <param name="totalResistance_Ohm">总串联电阻 R_total (Ω)</param>
    /// <param name="amplifierGain">功放电压放大倍数 G</param>
    /// <returns>FY8300 信号发生器应输出的直流偏置电压 Vdc</returns>
    public static double MagneticFieldToDcVoltage(
        double targetField_mT,
        double coilConstant_mTPerA,
        double totalResistance_Ohm,
        double amplifierGain)
    {
        if (coilConstant_mTPerA == 0.0 || amplifierGain == 0.0)
            throw new ArgumentException("线圈常数和放大倍数不能为零");

        // I = B / k
        // V_coil = I × R_total = B × R_total / k
        // Vdc = V_coil / G = B × R_total / (k × G)
        return targetField_mT * totalResistance_Ohm / (coilConstant_mTPerA * amplifierGain);
    }

    /// <summary>
    /// 正弦交流模式：计算能输出目标峰值磁场 Bp 的最大工作频率。
    ///
    /// 推导：
    ///   Vout_pp_max = 功放最大输出峰峰值电压上限
    ///   由 Vout_pp_max = 2 × Bp × Z / k
    ///   得 Z ≤ Vout_pp_max × k / (2 × Bp)
    ///   即 √(R_total² + (2πf_max × L_H)²) ≤ Vout_pp_max × k / (2 × Bp)
    ///   解得 f_max = √((Vout_pp_max × k / (2 × Bp))² - R_total²) / (2π × L_H)
    /// </summary>
    /// <param name="targetFieldPeak_mT">目标磁场峰值 Bp (mT)</param>
    /// <param name="coilConstant_mTPerA">线圈常数 k (mT/A)</param>
    /// <param name="totalResistance_Ohm">总串联电阻 R_total (Ω)，应为线圈电阻 + 功放输出电阻</param>
    /// <param name="inductance_mH">线圈电感 L (mH)</param>
    /// <param name="amplifierMaxOutputVpp">功放最大输出电压 Vpp 上限，位于功放输出端</param>
    /// <param name="amplifierGain">功放电压放大倍数 G；最大频率按功放输出端上限计算，此参数保留用于接口一致性</param>
    /// <returns>最大工作频率 (Hz)，电感为零时返回 +∞</returns>
    public static double CalculateMaxFrequency(
        double targetFieldPeak_mT,
        double coilConstant_mTPerA,
        double totalResistance_Ohm,
        double inductance_mH,
        double amplifierMaxOutputVpp,
        double amplifierGain)
    {
        // 除零保护
        if (targetFieldPeak_mT <= 0 || coilConstant_mTPerA <= 0)
            return 1000;

        if (inductance_mH == 0)
            return double.PositiveInfinity;

        double inductance_H = inductance_mH / 1000.0;

        // 直流工况检查：放大器能否输出所需 DC 电压
        double dcCoilVoltage = (targetFieldPeak_mT / coilConstant_mTPerA) * totalResistance_Ohm;
        if (dcCoilVoltage > amplifierMaxOutputVpp)
            throw new ArgumentException("最大电压不足以产生所需磁场");

        // Z_max = Vout_pp_max × k / (2 × Bp)
        double maxImpedance = amplifierMaxOutputVpp * coilConstant_mTPerA / (2.0 * targetFieldPeak_mT);

        double underSqrt = maxImpedance * maxImpedance - totalResistance_Ohm * totalResistance_Ohm;
        if (underSqrt < 0) underSqrt = 0;

        // f_max = ω_max / (2π) = √(Z_max² - R²) / (2π × L_H)
        return Math.Sqrt(underSqrt) / (2 * Math.PI * inductance_H);
    }
}
