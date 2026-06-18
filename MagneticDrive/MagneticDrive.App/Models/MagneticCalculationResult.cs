namespace MagneticDrive.Models;

public sealed class MagneticCalculationResult
{
    public Axis Axis { get; init; }
    public double TotalResistanceOhm { get; init; }
    public double InductiveReactanceOhm { get; init; }
    public double ImpedanceMagnitudeOhm { get; init; }
    public double PhaseAngleDegree { get; init; }
    public double SignalGeneratorVoltageVpp { get; init; }
    public double AmplifierOutputVoltageVpp { get; init; }
    public double CurrentPeakToPeakA { get; init; }
    public double CurrentPeakA { get; init; }
    public double CurrentRmsA { get; init; }
    public double CoilConstantMtPerA { get; init; }
    public double MagneticFieldRmsMt { get; init; }
    public double MagneticFieldPeakMt { get; init; }
    public bool IsVoltageOverload { get; init; }
    public bool IsCurrentOverload { get; init; }
    public bool IsOverload => IsVoltageOverload || IsCurrentOverload;
    public string? WarningMessage { get; init; }
}
