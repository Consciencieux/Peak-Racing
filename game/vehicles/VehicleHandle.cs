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

    public VehicleHandle(string id, RigidBody3D body)
    {
        Id = id;
        this.body = body;
        HalfSize = ((BoxShape3D)body.GetNode<CollisionShape3D>("CollisionShape3D").Shape).Size * 0.5f;
        Vector3 rearAxle = (body.GetNode<Node3D>("WheelRearLeft").Position + body.GetNode<Node3D>("WheelRearRight").Position) * 0.5f;
        Vector3 frontAxle = (body.GetNode<Node3D>("WheelFrontLeft").Position + body.GetNode<Node3D>("WheelFrontRight").Position) * 0.5f;
        Wheelbase = frontAxle.DistanceTo(rearAxle);
        MaxSteeringAngle = body.Get("max_steering_angle").AsSingle();
    }

    public RacingLimits GetRacingLimits(string surface)
    {
        Vector4 limits = body.Call("get_racing_limits", surface).AsVector4();
        return new RacingLimits(limits.X, limits.Y, limits.Z, limits.W);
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
    public void SetAssists(bool automatic, bool abs, bool traction)
    {
        body.Set("automatic_transmission", automatic);
        body.Set("enable_abs", abs);
        if (!traction) body.Set("traction_control_max_slip", 0.0f);
    }
}
