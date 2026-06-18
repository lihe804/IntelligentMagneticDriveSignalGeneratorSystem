namespace MagneticDrive.Models;

public sealed class MagneticCalculationInput
{
    public Axis Axis { get; init; }
    public double CoilResistanceOhm { get; init; }
    public double AmplifierOutputResistanceOhm { get; init; }
    public double InductanceH { get; init; }
    public double FrequencyHz { get; init; }
    public double CoilConstantMtPerA { get; init; }
    public double TargetMagneticFieldPeakMt { get; init; }
    public double AmplifierGain { get; init; } = 20.0;
    public double AmplifierMaxOutputVpp { get; init; } = 200.0;
    public double MaxCurrentPeakA { get; init; } = 1.0;
}
