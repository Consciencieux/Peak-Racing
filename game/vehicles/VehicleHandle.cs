using Godot;
using Racing.Core.AI;
using Racing.Core.Driving;

namespace Racing.Game.Vehicles;

public sealed class VehicleHandle
{
    private readonly RigidBody3D body;
    public string Id { get; }
    public RigidBody3D Body => body;
    public Vector3 HalfSize { get; }
    public float Wheelbase { get; }
    public float MaxSteeringAngle { get; }
    public bool ResetPending => body.Get("reset_pending").AsBool();
    public bool OutsideTrackLimits => body.Call("is_outside_track_limits").AsBool();
    private readonly RayCast3D frontLeft;
    private readonly RayCast3D frontRight;

    public VehicleHandle(string id, RigidBody3D body)
    {
        Id = id;
        this.body = body;
        HalfSize = ((BoxShape3D)body.GetNode<CollisionShape3D>("CollisionShape3D").Shape).Size * 0.5f;
        Vector3 rearAxle = (body.GetNode<Node3D>("WheelRearLeft").Position + body.GetNode<Node3D>("WheelRearRight").Position) * 0.5f;
        frontLeft = body.GetNode<RayCast3D>("WheelFrontLeft");
        frontRight = body.GetNode<RayCast3D>("WheelFrontRight");
        Vector3 frontAxle = (frontLeft.Position + frontRight.Position) * 0.5f;
        Wheelbase = frontAxle.DistanceTo(rearAxle);
        MaxSteeringAngle = body.Get("max_steering_angle").AsSingle();
    }

    public RacingLimits GetRacingLimits(string surface)
    {
        Vector4 limits = body.Call("get_racing_limits", surface).AsVector4();
        return new RacingLimits(limits.X, limits.Y, limits.Z, limits.W);
    }

    public SteeringFeedback ReadSteeringFeedback()
    {
        Vector3 local = body.GlobalBasis.Inverse() * body.LinearVelocity;
        // Driver input is right-positive while the wheel script uses left-positive steering.
        float leftSlip = frontLeft.IsColliding() ? -frontLeft.Get("slip_vector").AsVector2().X : 0;
        float rightSlip = frontRight.IsColliding() ? -frontRight.Get("slip_vector").AsVector2().X : 0;
        float frontSlip = MathF.Abs(leftSlip) >= MathF.Abs(rightSlip) ? leftSlip : rightSlip;
        bool grounded = body.Call("get_wheel_contact_count").AsInt32() > 0;
        return new SteeringFeedback(-local.Z, local.X, MaxSteeringAngle, grounded, frontSlip);
    }

    public void ApplyInput(DriverCommand command)
    {
        command = command.Clamped();
        body.Call("set_driver_command", command.Steering, command.Throttle, command.Brake, command.Handbrake, command.Clutch, command.GearDelta);
    }

    public float ProjectHalfSize(Basis basis, Vector3 axis) =>
        HalfSize.X * Math.Abs(basis.X.Dot(axis))
        + HalfSize.Y * Math.Abs(basis.Y.Dot(axis))
        + HalfSize.Z * Math.Abs(basis.Z.Dot(axis));

    public VehicleState ReadState()
    {
        float speed = -body.GlobalBasis.Z.Dot(body.LinearVelocity);
        return new VehicleState(speed, body.Get("motor_rpm").AsSingle(), body.Get("current_gear").AsInt32());
    }

    public void QueueReset(Transform3D pose) => body.Call("queue_reset", pose);
    public void RequestDriveDirection(bool reverse) => body.Call("request_drive_direction", reverse);
    public void SetAssists(bool automatic, bool abs, bool traction, bool stability) =>
        body.Call("set_assists", automatic, abs, traction, stability);
}
