using System.Numerics;
using Racing.Core.Tracks;

namespace Racing.Core.AI;

public readonly record struct RacingLimits(float LateralAcceleration, float Braking, float Drag, float TopSpeed)
{
    public float CornerSpeed(float curvature) =>
        Math.Min(TopSpeed, MathF.Sqrt(LateralAcceleration / Math.Abs(curvature)));

    public float BrakingAt(float speed, float curvature)
    {
        // Simplix CalcBraking, reduced to a flat track without downforce.
        float lateral = speed * speed * Math.Abs(curvature);
        float grip = MathF.Sqrt(Math.Max(0, LateralAcceleration * LateralAcceleration - lateral * lateral));
        return Math.Min(grip, Braking) + Drag * speed * speed;
    }
}

public readonly record struct LineSample(Vector3 Forward, float Curvature, float Speed);

// Closed-lane braking adapted from Speed Dreams Simplix for a flat circuit.
// Upstream: unitlane.cpp and unitfixcarparam.cpp at e98535c5 (GPL-2.0-or-later).
// Copyright (C) 2006–2014 Wolf-Dieter Beelitz, 2000 Eric Espie,
// 2002–2004 Bernhard Wymann and 2006–2007 Tim Foden.
public sealed class RacingLine
{
    public static float PreviewDistance(float speed) => 5f + speed * 0.2f;
    private readonly LineSample[] samples;
    private readonly float length;
    private readonly float step;
    public float Offset { get; }
    public RacingLimits Limits { get; }

    public RacingLine(LoopTrack track, float offset, RacingLimits limits)
    {
        Offset = offset;
        Limits = limits;
        length = track.Length;
        step = length / track.Count;
        samples = new LineSample[track.Count];
        var points = new Vector3[samples.Length];
        for (int i = 0; i < points.Length; i++)
        {
            float along = i * step;
            Vector3 right = Vector3.Normalize(Vector3.Cross(track.DirectionAt(along), Vector3.UnitY));
            points[i] = track.PointAt(along) + right * offset;
        }

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 previous = points[(i + points.Length - 1) % points.Length];
            Vector3 current = points[i];
            Vector3 next = points[(i + 1) % points.Length];
            Vector3 incoming = current - previous;
            Vector3 outgoing = next - current;
            Vector3 chord = next - previous;
            float curvature = -2 * Vector3.Cross(incoming, outgoing).Y /
                (incoming.Length() * outgoing.Length() * chord.Length());
            float speed = limits.CornerSpeed(curvature);
            samples[i] = new LineSample(Vector3.Normalize(chord), curvature, speed);
        }

        // Two laps allow braking information to propagate across the start line.
        for (int index = 2 * samples.Length - 1; index >= 0; index--)
        {
            int i = index % samples.Length;
            int next = (i + 1) % samples.Length;
            LineSample sample = samples[i];
            LineSample exit = samples[next];
            if (sample.Speed <= exit.Speed) continue;
            float distance = Vector3.Distance(points[i], points[next]);
            float curvature = (sample.Curvature + exit.Curvature) / 2;
            float low = exit.Speed;
            float high = sample.Speed;
            for (int pass = 0; pass < 10; pass++)
            {
                float entry = (low + high) / 2;
                float braking = limits.BrakingAt((entry + exit.Speed) / 2, curvature);
                if (entry * entry - exit.Speed * exit.Speed <= 2 * braking * distance)
                    low = entry;
                else
                    high = entry;
            }
            samples[i] = sample with { Speed = low };
        }
    }

    public LineSample Sample(float along)
    {
        along %= length;
        if (along < 0) along += length;
        float index = along / step;
        int i = Math.Min((int)index, samples.Length - 1);
        float t = Math.Clamp(index - i, 0, 1);
        LineSample a = samples[i];
        LineSample b = samples[(i + 1) % samples.Length];
        return new LineSample(Vector3.Normalize(Vector3.Lerp(a.Forward, b.Forward, t)),
            a.Curvature + (b.Curvature - a.Curvature) * t, a.Speed + (b.Speed - a.Speed) * t);
    }
}
