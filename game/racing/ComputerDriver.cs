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
        Vector3 tangent = TrackCoordinates.ToGodot(track.DirectionAt(projection.Along));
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
    private const float StoppedSpeed = 1;
    private const float LengthMargin = 3;
    private const float LateralMargin = 0.25f;
    private const float StoppedLookahead = 24f;
    private const float TightPassSpeed = 2.5f;
    private const float EdgeMargin = 0.5f;
    private const float RobotStep = 0.02f;
    private const float StalledMotion = 0.3f;
    private const float MotionHistorySeconds = 128 * RobotStep;
    private const float ReverseSeconds = 90 * RobotStep;
    internal const float MaxBrake = 0.85f;

    private enum Recovery { Driving, Reverse, SelectForward }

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
    private readonly Vector2[] motionHistory = new Vector2[Mathf.CeilToInt(MotionHistorySeconds * Engine.PhysicsTicksPerSecond)];
    private int motionSamples;
    private int nextMotionSample;
    private float reverseTime;
    private Recovery recovery;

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

    private void Rejoin(float lateral)
    {
        target = center;
        lineOffset = Math.Clamp(lateral, left.Offset, right.Offset);
        offsetSpeed = 0;
        previousBrakeError = 0;
    }

    public DriverCommand Drive(LoopTrack track, VehicleHandle car, TrafficCar[] field, int index, float delta, bool finished)
    {
        TrafficCar own = field[index];
        if (!finished && RecoverIfStuck(track, car, own, delta) is DriverCommand recoveryCommand)
            return recoveryCommand;

        float speed = Math.Max(0, own.Speed);
        float preview = PreviewBase + speed * PreviewTime;
        float stopDistance = speed * speed / (2 * limits.Braking);
        float horizon = (preview + stopDistance) / Math.Max(speed, SlowSpeed);
        int threat = FindTraffic(track, field, index, target.Offset, horizon);
        if (target != center && FindTraffic(track, field, index, center.Offset, horizon) < 0)
        {
            target = center;
        }
        else if (threat >= 0)
        {
            var blocker = field[threat];
            float reference = Math.Abs(blocker.Speed) < StoppedSpeed ? 0 : own.Track.Lateral;
            RacingLine away = blocker.Track.Lateral < reference ? right : left;
            RacingLine other = away == left ? right : left;
            if (FindTraffic(track, field, index, away.Offset, horizon) < 0)
                target = away;
            else if (FindTraffic(track, field, index, other.Offset, horizon) < 0)
                target = other;
        }

        MoveAcrossTrack(delta);
        float along = own.Track.Along;
        LineSample here = SamplePath(along);
        LineSample ahead = SamplePath(along + preview);
        float steering = Steer(track, car, own, here, ahead, speed, preview);
        float targetSpeed = finished ? Math.Min(here.Speed, 10) : here.Speed;
        targetSpeed = TrafficSpeed(track, field, index, targetSpeed, here.Curvature);
        return Pedals(steering, speed, targetSpeed, delta);
    }

    // Simplix IsStuck and Unstuck: detect a stopped car, back away, then resume forward drive.
    private DriverCommand? RecoverIfStuck(LoopTrack track, VehicleHandle car, TrafficCar own, float delta)
    {
        var body = car.Body;
        if (recovery == Recovery.Driving)
        {
            if (!IsStuck(body.GlobalPosition)) return null;
            if (body.GlobalBasis.Y.Dot(Vector3.Up) < 0.25f) return new DriverCommand(0, 0, 0, 1);
            if (!RearClear(car, 0)) return null;
            reverseTime = 0;
            recovery = Recovery.Reverse;
        }

        var state = car.ReadState();
        if (recovery == Recovery.Reverse)
        {
            if (state.Gear != -1)
            {
                car.RequestDriveDirection(reverse: true);
                return new DriverCommand(0, 0, MaxBrake);
            }

            reverseTime += delta;
            if (reverseTime >= ReverseSeconds || !RearClear(car, Math.Max(0, -state.ForwardSpeed)))
            {
                recovery = Recovery.SelectForward;
            }
            else
            {
                Vector3 tangent = TrackCoordinates.ToGodot(track.DirectionAt(own.Track.Along + 3));
                Vector3 local = body.GlobalBasis.Inverse() * tangent;
                float heading = MathF.Atan2(local.X, -local.Z);
                float angle = heading - 0.25f * own.Track.Lateral / track.Width;
                float steer = -angle / (100 * car.MaxSteeringAngle);
                if (ReverseSeconds - reverseTime <= 6 * RobotStep)
                    return new DriverCommand(steer, 0, MaxBrake);
                return new DriverCommand(steer, 1, 0);
            }
        }

        if (state.Gear <= 0)
        {
            car.RequestDriveDirection(reverse: false);
            return new DriverCommand(0, 0, MaxBrake);
        }

        recovery = Recovery.Driving;
        motionSamples = 0;
        Rejoin(own.Track.Lateral);
        return null;
    }

    private bool IsStuck(Vector3 position)
    {
        var current = new Vector2(position.X, position.Z);
        Vector2 previous = motionHistory[nextMotionSample];
        motionHistory[nextMotionSample] = current;
        nextMotionSample = (nextMotionSample + 1) % motionHistory.Length;
        if (motionSamples == motionHistory.Length)
            return current.DistanceSquaredTo(previous) < StalledMotion * StalledMotion;

        motionSamples++;
        return false;
    }

    private static bool RearClear(VehicleHandle car, float reverseSpeed)
    {
        var body = car.Body;
        Vector3 rear = body.GlobalBasis.Z;
        rear.Y = 0;
        rear = rear.Normalized();
        Vector3 side = Vector3.Up.Cross(rear);
        float clearance = car.HalfSize.Z + 0.65f + reverseSpeed * reverseSpeed / 8;
        var space = body.GetWorld3D().DirectSpaceState;
        var exclude = new Godot.Collections.Array<Rid> { body.GetRid() };
        for (int sample = -1; sample <= 1; sample++)
        {
            Vector3 from = body.GlobalPosition + Vector3.Up * 0.65f + side * (sample * car.HalfSize.X * 0.8f);
            var ray = PhysicsRayQueryParameters3D.Create(from, from + rear * clearance, body.CollisionMask, exclude);
            if (space.IntersectRay(ray).Count != 0) return false;
        }
        return true;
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

    private float Steer(LoopTrack track, VehicleHandle car, TrafficCar own, LineSample here, LineSample ahead, float speed, float preview)
    {
        Vector3 tangent = car.Body.GlobalBasis.Inverse() * TrackCoordinates.ToGodot(ahead.Forward);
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

        if (speed < SlowSpeed && (target != center || Math.Abs(own.Track.Lateral) > edgeOffset))
        {
            // At low speed, follow a circle from the rear axle to a point on the chosen line.
            float rear = car.Wheelbase / 2;
            float aimAlong = own.Track.Along - rear + 2.6f;
            Vector3 aimForward = TrackCoordinates.ToGodot(track.DirectionAt(aimAlong));
            Vector3 aim = TrackCoordinates.ToGodot(track.PointAt(aimAlong))
                + aimForward.Cross(Vector3.Up).Normalized() * target.Offset;
            Vector3 local = car.Body.ToLocal(aim) - Vector3.Back * rear;
            float chordSquared = local.X * local.X + local.Z * local.Z;
            float pursuit = MathF.Atan(2 * car.Wheelbase * local.X / Math.Max(0.01f, chordSquared));
            angle = Mathf.Lerp(pursuit, angle, Mathf.Clamp((speed - 3) / 2, 0, 1));
        }
        return Math.Clamp(angle / car.MaxSteeringAngle, -1, 1);
    }

    private int FindTraffic(LoopTrack track, TrafficCar[] field, int index, float lane, float horizon)
    {
        TrafficCar own = field[index];
        float closest = float.PositiveInfinity;
        int threat = -1;
        for (int i = 0; i < field.Length; i++)
        {
            if (i == index) continue;
            TrafficCar other = field[i];
            float distance = track.SignedDistance(own.Track.Along, other.Track.Along);
            if (Math.Abs(distance) >= closest) continue;
            float length = own.HalfLength + other.HalfLength;
            float width = own.HalfWidth + other.HalfWidth + LateralMargin;
            float futureDistance = distance + (other.Speed - Math.Max(own.Speed, SlowSpeed)) * horizon;
            bool overlaps = Math.Min(distance, futureDistance) < length + LengthMargin &&
                Math.Max(distance, futureDistance) > -length;
            bool stoppedAhead = Math.Abs(other.Speed) < StoppedSpeed && distance > 0 && distance < StoppedLookahead;
            float futureLateral = other.Track.Lateral + other.LateralSpeed * horizon;
            bool laneOccupied = Math.Min(other.Track.Lateral, futureLateral) <= lane + width &&
                Math.Max(other.Track.Lateral, futureLateral) >= lane - width;
            bool blocksLane = (overlaps || stoppedAhead) && laneOccupied;
            if (!blocksLane && !CrossesLane(own, other, distance, lane, horizon)) continue;
            closest = Math.Abs(distance);
            threat = i;
        }
        return threat;
    }

    // As in Simplix, evaluate lateral clearance at catch-up and while passing.
    private bool CrossesLane(TrafficCar own, TrafficCar other, float distance, float lane, float horizon)
    {
        float length = own.HalfLength + other.HalfLength;
        float relativeSpeed = other.Speed - own.Speed;
        float from = 0;
        float to = horizon;
        if (relativeSpeed == 0)
        {
            if (Math.Abs(distance) > length) to = -1;
        }
        else
        {
            float a = (-length - distance) / relativeSpeed;
            float b = (length - distance) / relativeSpeed;
            from = Math.Max(0, Math.Min(a, b));
            to = Math.Min(horizon, Math.Max(a, b));
        }

        if (from > to) return false;
        float abreast = relativeSpeed == 0 ? (from + to) / 2 : Math.Clamp(-distance / relativeSpeed, from, to);
        float start = SeparationAt(from);
        float middle = SeparationAt(abreast);
        float end = SeparationAt(to);
        float width = own.HalfWidth + other.HalfWidth + LateralMargin;
        return Math.Min(start, Math.Min(middle, end)) <= width &&
            Math.Max(start, Math.Max(middle, end)) >= -width;

        float SeparationAt(float time) => other.Track.Lateral + other.LateralSpeed * time -
            LaneChangePosition(own, lane, time);
    }

    private float LaneChangePosition(TrafficCar own, float lane, float time)
    {
        float offset = lane - own.Track.Lateral;
        if (offset == 0 || lateralAcceleration == 0) return own.Track.Lateral;
        float distance = Math.Abs(offset);
        float direction = Math.Sign(offset);
        // Use the same acceleration and stopping distance as MoveAcrossTrack.
        float initialSpeed = Math.Clamp(own.LateralSpeed * direction, 0, MathF.Sqrt(2 * lateralAcceleration * distance));
        float peakSpeed = MathF.Sqrt(lateralAcceleration * distance + initialSpeed * initialSpeed / 2);
        float brakeStart = (peakSpeed - initialSpeed) / lateralAcceleration;
        if (time <= brakeStart)
            return own.Track.Lateral + direction * (initialSpeed * time + 0.5f * lateralAcceleration * time * time);
        float timeToLane = Math.Max(0, brakeStart + peakSpeed / lateralAcceleration - time);
        return lane - direction * 0.5f * lateralAcceleration * timeToLane * timeToLane;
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

            float width = own.HalfWidth + other.HalfWidth + LateralMargin;
            if (Math.Abs(own.Track.Lateral - other.Track.Lateral) >= width &&
                Math.Abs(lineOffset - other.Track.Lateral) >= width)
                continue;

            float leaderSpeed = Math.Max(0, other.Speed);
            float followGap = Math.Clamp(leaderSpeed * 0.5f, 0.6f, LengthMargin);
            float gap = ahead - own.HalfLength - other.HalfLength - followGap;
            float catchSpeed = MathF.Sqrt(leaderSpeed * leaderSpeed + 2 * braking * Math.Max(0, gap));
            speed = Math.Min(speed, catchSpeed);
            if (leaderSpeed < StoppedSpeed && ahead < StoppedLookahead && Math.Abs(target.Offset - other.Track.Lateral) >= width)
                speed = Math.Min(speed, TightPassSpeed);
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
