using Godot;
using Racing.Core.AI;
using Racing.Core.Driving;
using Racing.Core.Racing;

namespace Racing.Game.Vehicles;

public sealed class VehicleHandle
{
    private readonly RigidBody3D body;
    private readonly Curve steeringCurve;
    public bool SteeringAssist { get; set; } = true;
    public string Id { get; }
    public RigidBody3D Body => body;
    public Vector3 HalfSize { get; }
    public float Wheelbase { get; }
    private readonly float mechanicalSteeringAngle;
    public bool ResetPending => body.Get("reset_pending").AsBool();

    public VehicleHandle(string id, RigidBody3D body)
    {
        Id = id;
        this.body = body;
        steeringCurve = body.Get("assisted_steering").As<Curve>();
        HalfSize = ((BoxShape3D)body.GetNode<CollisionShape3D>("CollisionShape3D").Shape).Size * 0.5f;
        Vector3 rearAxle = (body.GetNode<Node3D>("WheelRearLeft").Position + body.GetNode<Node3D>("WheelRearRight").Position) * 0.5f;
        Vector3 frontAxle = (body.GetNode<Node3D>("WheelFrontLeft").Position + body.GetNode<Node3D>("WheelFrontRight").Position) * 0.5f;
        Wheelbase = frontAxle.DistanceTo(rearAxle);
        mechanicalSteeringAngle = body.Get("max_steering_angle").AsSingle();
    }

    public RacingLimits GetRacingLimits(string surface, float brakePedal)
    {
        Vector4 limits = body.Call("get_racing_limits", surface, brakePedal).AsVector4();
        return new RacingLimits(limits.X, limits.Y, limits.Z, limits.W);
    }

    public void ApplyInput(DriverCommand command)
    {
        command = command.Clamped();
        body.Call("set_driver_command", command.Steering * SteeringRange, command.Throttle, command.Brake, command.Handbrake,
            command.Clutch, command.GearDelta, (int)command.Direction);
    }

    private float SteeringRange => SteeringAssist
        ? steeringCurve.Sample(Math.Abs(body.LinearVelocity.Dot(body.GlobalBasis.Z)) * 3.6f)
        : 1f;
    public float AvailableSteeringAngle => mechanicalSteeringAngle * SteeringRange;
    public float AppliedThrottle => body.Get("throttle_amount").AsSingle();

    public int RecommendedGearDelta(float throttle) => body.Call("recommended_gear_delta", throttle).AsInt32();

    public float ProjectHalfSize(Basis basis, Vector3 axis) =>
        HalfSize.X * Math.Abs(basis.X.Dot(axis))
        + HalfSize.Y * Math.Abs(basis.Y.Dot(axis))
        + HalfSize.Z * Math.Abs(basis.Z.Dot(axis));

    public VehicleState ReadState()
    {
        Vector3 velocity = body.LinearVelocity;
        float forward = -body.GlobalBasis.Z.Dot(velocity);
        return new VehicleState(forward, body.Get("motor_rpm").AsSingle(), body.Get("current_gear").AsInt32());
    }

    public SurfaceContact ReadContact()
    {
        bool grounded = false, legal = false, pit = false, off = false;
        foreach (string name in new[] { "WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight" })
        {
            var wheel = body.GetNode<RayCast3D>(name);
            if (!wheel.IsColliding() || wheel.Get("spring_force").AsSingle() <= 0) continue;
            grounded = true;
            if (wheel.GetCollider() is not Node3D surface) off = true;
            else if (surface.IsInGroup("LegalSurface")) legal = true;
            else if (surface.IsInGroup("PitLane")) pit = true;
            else off = true;
        }
        if (!grounded) return SurfaceContact.Air;
        if (legal) return pit || off ? SurfaceContact.Mixed : SurfaceContact.Legal;
        return pit && !off ? SurfaceContact.Pit : SurfaceContact.Off;
    }

    public bool TouchesWall()
    {
        foreach (Node3D other in body.GetCollidingBodies())
            if (other.IsInGroup("Wall")) return true;
        return false;
    }

    public void QueueReset(Transform3D pose) => body.Call("queue_reset", pose);
    public void SetAssists(bool automatic, bool abs, bool traction, bool stability) =>
        body.Call("set_assists", automatic, abs, traction, stability);
}
