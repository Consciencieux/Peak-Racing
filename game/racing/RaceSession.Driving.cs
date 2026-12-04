using Godot;
using Racing.Core.AI;
using Racing.Core.Driving;
using Racing.Core.Tracks;
using Racing.Game.Controls;
using Racing.Game.Tracks;
using Racing.Game.Vehicles;

namespace Racing.Game.Racing;

public partial class RaceSession
{
    private readonly PlayerDrivingInput playerInput = new();
    private ComputerDriver[] drivers = [];
    private TrafficCar[] traffic = [];
    private RacingLine? brakingLine;
    private readonly SpeedController cornerPedals = new();
    private string? brakingNotice;
    private DriverCommand previousPolicyCommand;

    private void InitializeDrivers()
    {
        bool planPlayerBraking = options.CornerBraking || options.BrakingIndicator;
        if (cars.Count == 1 && !planPlayerBraking) return;
        RacingLimits limits = cars[0].GetRacingLimits("Road", SpeedController.MaxBrake);
        var center = new RacingLine(track, 0, limits);
        if (planPlayerBraking) brakingLine = center;
        if (cars.Count == 1) return;

        traffic = new TrafficCar[cars.Count];
        drivers = new ComputerDriver[cars.Count - 1];
        float side = ComputerDriver.SideOffset(track, cars[0]);
        var left = new RacingLine(track, -side, limits);
        var right = new RacingLine(track, side, limits);
        if (model != null)
        {
            var expert = model.Residual
                ? new ComputerDriver(track, center, left, right, limits, projections[0].Lateral, manualGears: false)
                    { ForwardOnly = true }
                : null;
            policy = new PolicyDriver(model, track, cars[0], options.Laps, cars.Count, expert);
        }
        for (int index = 1; index < cars.Count; index++)
            drivers[index - 1] = new ComputerDriver(track, center, left, right, limits, projections[index].Lateral,
                manualGears: !options.Automatic);
    }

    private void UpdateDriving(float delta)
    {
        brakingNotice = null;
        var player = cars[0];
        if (policy != null) RefreshTraffic();
        if (rules.Get(player.Id).Finished)
            player.ApplyInput(default);
        else if (policy != null || !playerResetPending)
            player.ApplyInput(ReadPlayerCommand(player, delta));

        if (drivers.Length == 0) return;
        if (policy == null) RefreshTraffic();

        for (int index = 1; index < cars.Count; index++)
        {
            VehicleHandle car = cars[index];
            car.ApplyInput(drivers[index - 1].Drive(track, car, traffic, index, delta, rules.Get(car.Id).Finished));
        }
    }

    private void RefreshTraffic()
    {
        for (int index = 0; index < cars.Count; index++)
            traffic[index] = TrafficCar.Observe(track, cars[index], projections[index]);
    }

    private DriverCommand ReadPlayerCommand(VehicleHandle player, float delta)
    {
        var state = player.ReadState();
        if (policy != null)
        {
            bool establish = !policyStarted;
            policyStarted = true;
            var direction = policy.Directions(cars, traffic, rules, previousPolicyCommand, establish, camera);
            previousPolicyCommand = playerInput.FromDirections(state, options.Automatic, delta, direction.X, direction.Y,
                policy.Keyboard);
            return previousPolicyCommand;
        }
        var command = playerInput.Read(state, options.Automatic, delta);
        if (brakingLine == null) return command;

        var position = projections[0];
        float targetSpeed = brakingLine.Sample(position.Along).Speed;
        Vector3 forward = TrackCoordinates.ToGodot(track.DirectionAt(position.Along));
        // Leave the pedals free when creeping back onto the road or reversing.
        if (state.Gear <= 0 || state.ForwardSpeed < 1f || player.Body.LinearVelocity.Dot(forward) <= 0 || command.Handbrake > 0)
        {
            cornerPedals.Reset();
            return command;
        }

        Vector3 velocity = player.Body.LinearVelocity.Slide(Vector3.Up);
        float speed = velocity.Length();
        float lateralSpeed = velocity.Dot(forward.Cross(Vector3.Up).Normalized());
        var limits = brakingLine.Limits;
        (float Throttle, float Brake) pedals = (1f, 0f);
        if (targetSpeed < limits.TopSpeed) pedals = cornerPedals.Update(speed, targetSpeed, delta);
        else cornerPedals.Reset();
        // Reserve enough road ahead to respond at the current speed.
        float preview = Math.Max(RacingLine.PreviewDistance(speed), speed * speed / (2 * limits.LateralAcceleration));
        float usableWidth = track.Width / 2 - player.HalfSize.X;
        if (Math.Abs(position.Lateral + lateralSpeed * preview / Math.Max(speed, 0.01f)) > usableWidth)
        {
            float cornerSpeed = limits.CornerSpeed(RecoveryCurvature(player, position, velocity, preview, usableWidth));
            if (cornerSpeed < speed)
            {
                float deceleration = (speed * speed - cornerSpeed * cornerSpeed) / (2 * preview);
                float brake = SpeedController.MaxBrake * Math.Min(1f, deceleration / limits.Braking);
                pedals = (0f, Math.Max(pedals.Brake, brake));
            }
        }
        if (options.BrakingIndicator && pedals.Brake > command.Brake)
            brakingNotice = options.CornerBraking ? "自动刹车" : "刹车";
        if (!options.CornerBraking) return command;
        float throttle = Math.Min(command.Throttle, pedals.Throttle);
        if (Math.Abs(position.Lateral) > track.Width / 2 && lateralSpeed * position.Lateral > 0)
            throttle = Math.Min(throttle, player.AppliedThrottle);
        return command with
        {
            Throttle = throttle,
            Brake = Math.Max(command.Brake, pedals.Brake)
        };
    }

    private float RecoveryCurvature(VehicleHandle player, TrackProjection position, Vector3 velocity,
        float preview, float usableWidth)
    {
        float ahead = position.Along + preview;
        Vector3 roadRight = TrackCoordinates.ToGodot(track.DirectionAt(ahead)).Cross(Vector3.Up).Normalized();
        Vector3 chord = (TrackCoordinates.ToGodot(track.PointAt(ahead)) - player.Body.GlobalPosition).Slide(Vector3.Up);
        Vector3 travelRight = velocity.Normalized().Cross(Vector3.Up);
        // Choose the point across the road ahead that needs the least change in direction.
        float across = roadRight.Dot(travelRight);
        float offset = Math.Abs(across) > 0.001f
            ? Math.Clamp(-chord.Dot(travelRight) / across, -usableWidth, usableWidth)
            : Math.Clamp(position.Lateral, -usableWidth, usableWidth);
        chord += roadRight * offset;
        return 2 * chord.Dot(travelRight) / Math.Max(0.01f, chord.LengthSquared());
    }

    private void ResetPlayer()
    {
        if (playerResetPending) return;

        var car = cars[0];
        float spacing = car.HalfSize.Z * 2 + 1;
        float side = Math.Min(track.Width * 0.25f, track.Width / 2 - car.HalfSize.X - 0.4f);
        float along = projections[0].Along;
        for (int step = 0; step <= 6; step++)
        {
            float at = along - step * spacing;
            Vector3 forward = TrackCoordinates.ToGodot(track.DirectionAt(at));
            Vector3 right = forward.Cross(Vector3.Up).Normalized();
            foreach (float lane in new[] { 0f, side, -side })
            {
                Vector3 position = TrackCoordinates.ToGodot(track.PointAt(at)) + right * lane + Vector3.Up * 0.7f;
                var pose = new Transform3D(Basis.LookingAt(forward, Vector3.Up), position);
                if (!PlayerResetSpaceIsClear(pose)) continue;
                playerInput.Reset();
                cornerPedals.Reset();
                playerResetPending = true;
                rules.DiscardLap(car.Id);
                car.QueueReset(pose);
                chaseCamera.ResetMotion();
                return;
            }
        }

        resetAlertLeft = 2;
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
