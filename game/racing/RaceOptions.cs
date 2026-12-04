using Racing.Game.Tracks;

namespace Racing.Game.Racing;

public enum RaceMode { QuickRace, TimeTrial, DriverShowcase }

public sealed record RaceOptions(CircuitDefinition Circuit, RaceMode Mode, int Laps)
{
    public bool Automatic { get; init; } = true;
    public bool Abs { get; init; } = true;
    public bool TractionControl { get; init; } = true;
    public bool SteeringAssist { get; init; } = true;
    public bool CornerBraking { get; init; } = true;
    public bool BrakingIndicator { get; init; } = true;
    public bool StabilityControl { get; init; } = true;
    public string CameraHint { get; init; } = "C";
    public string ResetHint { get; init; } = "R";
}
