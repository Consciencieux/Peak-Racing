namespace Racing.Core.Driving;

/// <summary>Right steering is positive. Clutch is fully disengaged at one.</summary>
public readonly record struct DriverCommand(
    float Steering, float Throttle, float Brake, float Handbrake = 0,
    float Clutch = 0, int GearDelta = 0)
{
    public DriverCommand Clamped() => new(
        Math.Clamp(Steering, -1, 1), Math.Clamp(Throttle, 0, 1),
        Math.Clamp(Brake, 0, 1), Math.Clamp(Handbrake, 0, 1),
        Math.Clamp(Clutch, 0, 1), Math.Clamp(GearDelta, -1, 1));
}
