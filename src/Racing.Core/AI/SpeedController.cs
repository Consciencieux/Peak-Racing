namespace Racing.Core.AI;

// Simplix BrakingForceController, shared by computer drivers and optional corner braking.
// Speed Dreams unitdriver.cpp, e98535c5, GPL-2.0-or-later.
// Copyright (C) 2006–2014 Wolf-Dieter Beelitz, 2000 Eric Espie,
// 2002–2004 Bernhard Wymann and 2006–2007 Tim Foden.
public sealed class SpeedController
{
    public const float MaxBrake = 0.85f;
    public float PreviousBrakeError { get; private set; }

    public void Reset() => PreviousBrakeError = 0;

    public (float Throttle, float Brake) Update(float speed, float targetSpeed, float delta)
    {
        float error = speed - targetSpeed;
        float brakeError = error * error * error;
        float brake = Math.Clamp(20 * brakeError + 30 * (brakeError - PreviousBrakeError) * 0.02f / delta, 0, MaxBrake);
        PreviousBrakeError = brakeError;
        if (targetSpeed <= 0) return (0, MaxBrake);
        if (error < 0) return (1, 0);
        if (error < 0.1f) return (0.06f, 0);
        return (0, brake);
    }
}
