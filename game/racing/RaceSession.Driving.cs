using Godot;
using Racing.Core.AI;
using Racing.Core.Driving;
using Racing.Game.Controls;
using Racing.Game.Tracks;
using Racing.Game.Vehicles;

namespace Racing.Game.Racing;

public partial class RaceSession
{
    private readonly SteeringController playerSteering = new();
    private int connectedPads = -1;
    private ComputerDriver[] drivers = [];
    private TrafficCar[] traffic = [];

    private void InitializeDrivers()
    {
        if (cars.Count == 1) return;

        traffic = new TrafficCar[cars.Count];
        drivers = new ComputerDriver[cars.Count - 1];
        RacingLimits limits = cars[1].GetRacingLimits("Road");
        limits = limits with { Braking = limits.Braking * ComputerDriver.MaxBrake };
        float side = ComputerDriver.SideOffset(track, cars[1]);
        var center = new RacingLine(track, 0, limits);
        var left = new RacingLine(track, -side, limits);
        var right = new RacingLine(track, side, limits);
        for (int index = 1; index < cars.Count; index++)
            drivers[index - 1] = new ComputerDriver(track, center, left, right, limits, projections[index].Lateral);
    }

    private void UpdateDriving(float delta)
    {
        int pads = Input.GetConnectedJoypads().Count;
        if (connectedPads != pads)
        {
            connectedPads = pads;
            ResetPlayerControl();
        }

        if (!playerResetPending)
        {
            var player = cars[0];
            DriverCommand command = PlayerDrivingInput.Read();
            float steer = playerSteering.Update(command.Steering,
                player.ReadSteeringFeedback(), options.SteeringResponse, delta);
            player.ApplyInput(command with { Steering = steer });
        }

        if (drivers.Length == 0) return;
        for (int index = 0; index < cars.Count; index++)
            traffic[index] = TrafficCar.Observe(track, cars[index], projections[index]);

        for (int index = 1; index < cars.Count; index++)
        {
            VehicleHandle car = cars[index];
            car.ApplyInput(drivers[index - 1].Drive(track, car, traffic, index, delta, rules.Get(car.Id).Finished));
        }
    }

    private void ResetPlayerControl()
    {
        playerSteering.Reset();
    }

    private void ResetPlayer()
    {
        if (playerResetPending) return;

        var car = cars[0];
        var progress = rules.Get(car.Id);
        int lastGate = (progress.NextCheckpoint + CheckpointCount - 1) % CheckpointCount;
        float sectionStart = progress.Started ? rules.CheckpointDistance(lastGate) : -48;
        float sectionEnd = rules.CheckpointDistance(progress.NextCheckpoint);
        float sectionLength = track.SignedDistance(sectionStart, sectionEnd);
        float spawnSpacing = car.HalfSize.Z * 2 + 1;
        float side = Math.Min(track.Width * 0.25f, track.Width / 2 - car.HalfSize.X - 0.4f);
        float preferredSide = MathF.CopySign(side, projections[0].Lateral);
        float edgeClearance = car.HalfSize.Z + 0.5f;
        for (float offset = edgeClearance; offset <= sectionLength - edgeClearance; offset += spawnSpacing)
        {
            float along = progress.Started ? sectionStart + offset : sectionEnd - offset;
            Vector3 forward = TrackCoordinates.ToGodot(track.DirectionAt(along));
            Vector3 right = forward.Cross(Vector3.Up).Normalized();
            foreach (float lane in new[] { preferredSide, -preferredSide, 0 })
            {
                Vector3 position = TrackCoordinates.ToGodot(track.PointAt(along)) + right * lane + Vector3.Up * 0.7f;
                var pose = new Transform3D(Basis.LookingAt(forward, Vector3.Up), position);
                if (!PlayerResetSpaceIsClear(pose)) continue;
                ResetPlayerControl();
                playerResetPending = true;
                rules.InvalidateLap(car.Id);
                car.QueueReset(pose);
                return;
            }
        }
    }

    private bool PlayerResetSpaceIsClear(Transform3D pose)
    {
        VehicleHandle car = cars[0];
        for (int index = 1; index < cars.Count; index++)
        {
            VehicleHandle other = cars[index];
            Transform3D space = other.Body.GlobalTransform;
            Vector3 delta = space.Origin - pose.Origin;
            Vector3 right = pose.Basis.X;
            Vector3 along = pose.Basis.Z;
            float halfWidth = car.HalfSize.X + other.ProjectHalfSize(space.Basis, right) + 0.4f;
            float approach = Math.Max(0, -other.Body.LinearVelocity.Dot(delta.Normalized()) * 0.6f);
            float halfLength = car.HalfSize.Z + other.ProjectHalfSize(space.Basis, along) + 1;
            if (Math.Abs(delta.Dot(right)) < halfWidth && Math.Abs(delta.Dot(along)) < halfLength + approach)
                return false;
        }
        return true;
    }
}
