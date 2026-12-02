using Godot;
using Racing.Core.AI;
using Racing.Core.Driving;
using Racing.Core.Tracks;
using Racing.Game.Tracks;
using Racing.Game.Vehicles;

namespace Racing.Game.Racing;

internal readonly record struct TrafficCar(TrackProjection Track, float Speed, float LateralSpeed, float HalfLength, float HalfWidth)
{
    public static TrafficCar Observe(LoopTrack track, VehicleHandle car, TrackProjection projection)
    {
        Vector3 tangent = CircuitFactory.ToGodot(track.DirectionAt(projection.Along));
        Vector3 right = tangent.Cross(Vector3.Up).Normalized();
        var velocity = car.Body.LinearVelocity;
        return new TrafficCar(projection, velocity.Dot(tangent), velocity.Dot(right),
            car.ProjectHalfSize(car.Body.GlobalBasis, tangent), car.ProjectHalfSize(car.Body.GlobalBasis, right));
    }
}

// Steering, braking and lane changes adapted from Speed Dreams Simplix for a flat circuit.
// Upstream: unitdriver.cpp, unitopponent.cpp and unitcollision.cpp at e98535c5 (GPL-2.0-or-later).
// Copyright (C) 2006–2014 Wolf-Dieter Beelitz, 2000 Eric Espie,
// 2002–2004 Bernhard Wymann and 2006–2007 Tim Foden.
internal sealed class ComputerDriver
{
    private const float PreviewBase = 5;
    private const float PreviewTime = 0.2f;
    private const float SlowSpeed = 5;
    private const float LengthMargin = 3;
    private const float EdgeMargin = 0.5f;
    private const float RobotStep = 0.02f;
    internal const float MaxBrake = 0.85f;

    private readonly RacingLine center;
    private readonly RacingLine left;
    private readonly RacingLine right;
    private readonly RacingLimits limits;
    private readonly float edgeOffset;
    private readonly float lateralAcceleration;
    private RacingLine target;
    private float lineOffset;
    private float offsetSpeed;
    private float previousBrakeError;

    public ComputerDriver(LoopTrack track, RacingLine center, RacingLine left, RacingLine right, RacingLimits limits, float gridOffset)
    {
        this.center = center;
        this.left = left;
        this.right = right;
        this.limits = limits;
        edgeOffset = right.Offset;
        float halfRoad = track.Width / 2;
        // Simplix Runaround expresses lateral acceleration in lane fractions per robot step squared.
        lateralAcceleration = edgeOffset * (0.00010f * 8 / (EdgeMargin + halfRoad)) / (RobotStep * RobotStep);
        target = center;
        Rejoin(gridOffset);
    }

    public static float SideOffset(LoopTrack track, VehicleHandle car) =>
        Math.Max(0, track.Width / 2 - car.HalfSize.X - EdgeMargin);

    public void Rejoin(float lateral)
    {
        target = center;
        lineOffset = Math.Clamp(lateral, left.Offset, right.Offset);
        offsetSpeed = 0;
        previousBrakeError = 0;
    }

    public DriverCommand Drive(LoopTrack track, VehicleHandle car, TrafficCar[] field, int index, float delta, bool finished)
    {
        TrafficCar own = field[index];
        float speed = Math.Max(0, own.Speed);
        float preview = PreviewBase + speed * PreviewTime;
        float stopDistance = speed * speed / (2 * limits.Braking);
        float horizon = (preview + stopDistance) / Math.Max(speed, SlowSpeed);
        int threat = FindTraffic(track, field, index, target.Offset, horizon);
        if (target != center && FindTraffic(track, field, index, center.Offset, horizon, checkCrossing: true) < 0)
        {
            target = center;
        }
        else if (threat >= 0)
        {
            RacingLine away = field[threat].Track.Lateral < own.Track.Lateral ? right : left;
            RacingLine other = away == left ? right : left;
            if (FindTraffic(track, field, index, away.Offset, horizon, checkCrossing: true) < 0)
                target = away;
            else if (FindTraffic(track, field, index, other.Offset, horizon, checkCrossing: true) < 0)
                target = other;
        }

        MoveAcrossTrack(delta);
        float along = own.Track.Along;
        LineSample here = SamplePath(along);
        LineSample ahead = SamplePath(along + preview);
        float steering = Steer(car, own, here, ahead, speed, preview);
        float targetSpeed = finished ? Math.Min(here.Speed, 10) : here.Speed;
        targetSpeed = TrafficSpeed(track, field, index, targetSpeed, here.Curvature);
        return Pedals(steering, speed, targetSpeed, delta);
    }

    // Simplix samples the heading and curvature on the same lane used by its speed plan.
    private LineSample SamplePath(float along)
    {
        LineSample middle = center.Sample(along);
        if (edgeOffset == 0 || lineOffset == 0) return middle;
        LineSample outside = (lineOffset < 0 ? left : right).Sample(along);
        float t = Math.Abs(lineOffset) / edgeOffset;
        return new LineSample(System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Lerp(middle.Forward, outside.Forward, t)),
            Mathf.Lerp(middle.Curvature, outside.Curvature, t), Mathf.Lerp(middle.Speed, outside.Speed, t));
    }

    private void MoveAcrossTrack(float delta)
    {
        float remaining = target.Offset - lineOffset;
        if (remaining == 0) return;
        float desired = MathF.CopySign(MathF.Sqrt(2 * lateralAcceleration * Math.Abs(remaining)), remaining);
        offsetSpeed = Mathf.MoveToward(offsetSpeed, desired, lateralAcceleration * delta);
        float next = lineOffset + offsetSpeed * delta;
        if ((target.Offset - next) * remaining <= 0)
        {
            lineOffset = target.Offset;
            offsetSpeed = 0;
        }
        else
        {
            lineOffset = Math.Clamp(next, left.Offset, right.Offset);
        }
    }

    private float Steer(VehicleHandle car, TrafficCar own, LineSample here, LineSample ahead, float speed, float preview)
    {
        Vector3 tangent = car.Body.GlobalBasis.Inverse() * CircuitFactory.ToGodot(ahead.Forward);
        float angle = MathF.Atan2(tangent.X, -tangent.Z);
        float error = lineOffset - own.Track.Lateral;
        angle += 0.15f * MathF.Atan(1.2f * error + 12 * (offsetSpeed - own.LateralSpeed) * RobotStep);

        if (speed >= SlowSpeed)
        {
            float curvature = (here.Curvature + ahead.Curvature) / 2;
            float yawError = curvature * speed + car.Body.AngularVelocity.Y;
            float curvatureChange = (ahead.Curvature - here.Curvature) * speed / preview;
            angle += 0.08f * (yawError + curvatureChange);
            angle += MathF.Atan(car.Wheelbase * curvature);
        }

        return Math.Clamp(angle / car.MaxSteeringAngle, -1, 1);
    }

    private static int FindTraffic(LoopTrack track, TrafficCar[] field, int index, float lane, float horizon,
        bool checkCrossing = false)
    {
        TrafficCar own = field[index];
        float closest = float.PositiveInfinity;
        int threat = -1;
        for (int i = 0; i < field.Length; i++)
        {
            if (i == index) continue;
            TrafficCar other = field[i];
            float distance = track.SignedDistance(own.Track.Along, other.Track.Along);
            float length = own.HalfLength + other.HalfLength;
            float width = own.HalfWidth + other.HalfWidth;
            bool sideBySide = Math.Abs(distance) < length;
            float lateralStart = checkCrossing && sideBySide ? Math.Min(own.Track.Lateral, lane) : lane;
            float lateralEnd = checkCrossing && sideBySide ? Math.Max(own.Track.Lateral, lane) : lane;
            float predictedLateral = other.Track.Lateral + other.LateralSpeed * horizon;
            if (Math.Min(other.Track.Lateral, predictedLateral) > lateralEnd + width ||
                Math.Max(other.Track.Lateral, predictedLateral) < lateralStart - width)
                continue;

            float futureDistance = distance + (other.Speed - own.Speed) * horizon;
            bool overlaps = Math.Min(distance, futureDistance) < length + LengthMargin &&
                Math.Max(distance, futureDistance) > -length;
            if (!overlaps || Math.Abs(distance) >= closest) continue;
            closest = Math.Abs(distance);
            threat = i;
        }
        return threat;
    }

    private float TrafficSpeed(LoopTrack track, TrafficCar[] field, int index, float speed, float curvature)
    {
        TrafficCar own = field[index];
        float braking = limits.BrakingAt(Math.Max(0, own.Speed), curvature);
        for (int i = 0; i < field.Length; i++)
        {
            if (i == index) continue;
            TrafficCar other = field[i];
            float ahead = track.SignedDistance(own.Track.Along, other.Track.Along);
            if (ahead <= 0) continue;

            float width = own.HalfWidth + other.HalfWidth;
            if (Math.Abs(own.Track.Lateral - other.Track.Lateral) >= width &&
                Math.Abs(lineOffset - other.Track.Lateral) >= width)
                continue;

            float gap = ahead - own.HalfLength - other.HalfLength - LengthMargin;
            float leaderSpeed = Math.Max(0, other.Speed);
            float catchSpeed = MathF.Sqrt(leaderSpeed * leaderSpeed + 2 * braking * Math.Max(0, gap));
            speed = Math.Min(speed, catchSpeed);
        }
        return speed;
    }

    private DriverCommand Pedals(float steer, float speed, float targetSpeed, float delta)
    {
        // Simplix BrakingForceController: cubic speed error and proportional/derivative brake feedback.
        float error = speed - targetSpeed;
        float brakeError = error * error * error;
        float brake = Math.Clamp(20 * brakeError + 30 * (brakeError - previousBrakeError) * RobotStep / delta, 0, MaxBrake);
        previousBrakeError = brakeError;
        if (targetSpeed <= 0) return new DriverCommand(steer, 0, MaxBrake);
        if (error < 0) return new DriverCommand(steer, 1, 0);
        if (error < 0.1f) return new DriverCommand(steer, 0.06f, 0);
        return new DriverCommand(steer, 0, brake);
    }
}
