using Godot;
using Racing.Core.AI;
using Racing.Core.Driving;
using Racing.Game.Tracks;
using Racing.Game.Vehicles;

namespace Racing.Game.Racing;

public partial class RaceSession
{
    private ComputerDriver?[] drivers = [];
    private TrafficCar[] traffic = [];
    private Transform3D?[] reservedResetPoses = [];
    private float[] recoveryTime = [];

    private void InitializeDrivers()
    {
        drivers = new ComputerDriver?[cars.Count];
        traffic = new TrafficCar[cars.Count];
        reservedResetPoses = new Transform3D?[cars.Count];
        recoveryTime = new float[cars.Count];
        if (cars.Count == 1) return;

        RacingLimits limits = cars[1].GetRacingLimits("Road");
        limits = limits with { Braking = limits.Braking * ComputerDriver.MaxBrake };
        float side = ComputerDriver.SideOffset(track, cars[1]);
        var center = new RacingLine(track, 0, limits);
        var left = new RacingLine(track, -side, limits);
        var right = new RacingLine(track, side, limits);
        for (int i = 1; i < cars.Count; i++)
            drivers[i] = new ComputerDriver(track, center, left, right, limits, projections[i].Lateral);
    }

    private void UpdateDriving(float delta)
    {
        if (cars.Count > 1)
            for (int i = 0; i < cars.Count; i++)
                traffic[i] = TrafficCar.Observe(track, cars[i], projections[i]);

        for (int i = 0; i < cars.Count; i++)
        {
            VehicleHandle car = cars[i];
            if (car.ResetPending) continue;
            reservedResetPoses[i] = null;
            if (drivers[i] is not ComputerDriver driver)
            {
                car.ApplyInput(PlayerCommand());
                continue;
            }

            var progress = rules.Get(car.Id);
            if (!progress.Finished)
            {
                float beyondGate = track.SignedDistance(rules.CheckpointDistance(progress.NextCheckpoint), projections[i].Along);
                bool derailed = beyondGate > 8 || car.Body.GlobalBasis.Y.Dot(Vector3.Up) < 0.25f
                    || projections[i].DistanceSquared > track.Width * track.Width;
                recoveryTime[i] = derailed ? recoveryTime[i] + delta : 0;
                if (recoveryTime[i] >= 2.5f) RequestReset(i);
            }
            if (!car.ResetPending)
                car.ApplyInput(driver.Drive(track, car, traffic, i, delta, progress.Finished));
        }
    }

    private DriverCommand PlayerCommand() => new(
        Math.Clamp(Input.GetAxis("drive_left", "drive_right") * options.SteeringSensitivity, -1, 1),
        Input.GetActionStrength("accelerate"), Input.GetActionStrength("brake"),
        Input.GetActionStrength("handbrake"), Input.GetActionStrength("clutch"),
        (Input.IsActionJustPressed("shift_up") ? 1 : 0) - (Input.IsActionJustPressed("shift_down") ? 1 : 0));

    private Transform3D? Reset(int index)
    {
        VehicleHandle car = cars[index];
        if (car.ResetPending) return null;
        var progress = rules.Get(car.Id);
        int lastGate = (progress.NextCheckpoint + CheckpointCount - 1) % CheckpointCount;
        float sectionStart = progress.Started ? rules.CheckpointDistance(lastGate) : -48;
        float sectionEnd = rules.CheckpointDistance(progress.NextCheckpoint);
        float sectionLength = track.SignedDistance(sectionStart, sectionEnd);
        float spawnSpacing = car.HalfSize.Z * 2 + 1;
        float side = Math.Min(track.Width * 0.25f, track.Width / 2 - car.HalfSize.X - 0.4f);
        float preferredSide = MathF.CopySign(side, projections[index].Lateral);
        float edgeClearance = car.HalfSize.Z + 0.5f;
        // Keep each candidate between the last cleared gate and the next required one.
        for (float offset = edgeClearance; offset <= sectionLength - edgeClearance; offset += spawnSpacing)
        {
            float along = progress.Started ? sectionStart + offset : sectionEnd - offset;
            foreach (float lane in new[] { preferredSide, -preferredSide, 0 })
            {
                Vector3 forward = CircuitFactory.ToGodot(track.DirectionAt(along));
                Vector3 right = forward.Cross(Vector3.Up).Normalized();
                Vector3 position = CircuitFactory.ToGodot(track.PointAt(along)) + right * lane + Vector3.Up * 0.7f;
                var pose = new Transform3D(Basis.LookingAt(forward, Vector3.Up), position);
                if (!ResetSpaceIsClear(index, pose)) continue;
                reservedResetPoses[index] = pose;
                drivers[index]?.Rejoin(lane);
                recoveryTime[index] = 0;
                car.QueueReset(pose);
                return pose;
            }
        }
        return null;
    }

    private bool ResetSpaceIsClear(int index, Transform3D pose)
    {
        VehicleHandle car = cars[index];
        for (int i = 0; i < cars.Count; i++)
        {
            if (i == index) continue;
            VehicleHandle other = cars[i];
            Transform3D space = reservedResetPoses[i] ?? other.Body.GlobalTransform;
            Vector3 delta = space.Origin - pose.Origin;
            Vector3 right = pose.Basis.X;
            Vector3 along = pose.Basis.Z;
            float halfWidth = car.HalfSize.X + other.ProjectHalfSize(space.Basis, right) + 0.4f;
            // Leave room for an approaching car while the restored car settles on the road.
            float approach = Math.Max(0, other.Body.LinearVelocity.Dot(delta.Normalized()) * -0.6f);
            float halfLength = car.HalfSize.Z + other.ProjectHalfSize(space.Basis, along) + 1;
            if (Math.Abs(delta.Dot(right)) < halfWidth && Math.Abs(delta.Dot(along)) < halfLength + approach)
                return false;
        }
        return true;
    }
}
