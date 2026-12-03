namespace Racing.Game.Racing;

public sealed record RaceOptions
{
    public const int DefaultLaps = 3;

    public bool TimeTrial { get; init; }
    public bool Automatic { get; init; } = true;
    public bool Abs { get; init; } = true;
    public bool TractionControl { get; init; } = true;
    public bool StabilityControl { get; init; } = true;
    public int Laps { get; init; } = DefaultLaps;
    public float SteeringResponse { get; init; } = 1;
    public string CameraHint { get; init; } = "C";
    public string ResetHint { get; init; } = "R";
}
