using Godot;
using Racing.Game.Vehicles;

namespace Racing.Game.Racing;

public sealed class ChaseCamera
{
    private readonly Camera3D camera;
    private readonly ShapeCast3D clearance = new()
    {
        Name = "CameraClearance",
        Shape = new SphereShape3D { Radius = 0.24f },
        Margin = 0.06f,
        MaxResults = 1,
        Enabled = false,
        PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off
    };
    private float heading;
    private float armLength;
    private bool snap = true;

    public ChaseCamera(Camera3D camera) => this.camera = camera;

    public void SnapNext() => snap = true;

    public void Update(RigidBody3D car, int mode, float delta)
    {
        Transform3D pose = car.GetGlobalTransformInterpolated();
        float smoothing = 1 - MathF.Exp(-delta * 7);
        var visual = car.GetNode<VehicleVisual>("Visual");
        if (mode == 0)
            Follow(car, pose, visual.GetCameraAnchor(0).Position, smoothing);
        else
            camera.GlobalTransform = visual.GetCameraAnchor(mode).GetGlobalTransformInterpolated();

        float fov = 65 + Math.Clamp(car.LinearVelocity.Length() * 0.25f, 0, 10);
        camera.Fov = snap ? fov : Mathf.Lerp(camera.Fov, fov, smoothing);
        snap = false;
    }

    private void Follow(RigidBody3D car, Transform3D pose, Vector3 anchor, float smoothing)
    {
        Vector3 back = pose.Basis.Z;
        back.Y = 0;
        if (back.LengthSquared() > 0.0001f)
        {
            back = back.Normalized();
            Vector3 planarVelocity = car.LinearVelocity;
            planarVelocity.Y = 0;
            if (planarVelocity.LengthSquared() > 4f && planarVelocity.Dot(back) < 0)
                back = back.Lerp((-planarVelocity).Normalized(), 0.2f).Normalized();
            float nextHeading = MathF.Atan2(back.X, back.Z);
            heading = snap ? nextHeading : Mathf.LerpAngle(heading, nextHeading, smoothing);
        }

        if (!clearance.IsInsideTree())
        {
            camera.AddSibling(clearance);
            clearance.CollisionMask = car.CollisionMask;
            clearance.AddException(car);
        }

        Vector3 forward = Vector3.Forward.Rotated(Vector3.Up, heading);
        Vector3 pivot = pose.Origin + Vector3.Up * 1.4f;
        Vector3 desired = pose.Origin + anchor.Rotated(Vector3.Up, heading);
        Vector3 offset = desired - pivot;
        clearance.GlobalTransform = new Transform3D(Basis.Identity, pivot);
        clearance.TargetPosition = offset;
        clearance.ForceShapecastUpdate();

        float desiredLength = offset.Length();
        float safeLength = clearance.IsColliding() ? desiredLength * clearance.GetClosestCollisionSafeFraction() : desiredLength;
        armLength = snap || safeLength < armLength ? safeLength : Mathf.Lerp(armLength, safeLength, smoothing);
        camera.GlobalPosition = pivot + offset.Normalized() * armLength;
        camera.LookAt(pose.Origin + Vector3.Up * 0.7f + forward * 6.5f, Vector3.Up);
    }
}
