using Godot;

namespace Racing.Game.Vehicles;

public static class VehicleFactory
{
    public static VehicleHandle Create(Node parent, string id, Transform3D pose, Color color, bool isPlayer)
    {
        var body = GD.Load<PackedScene>("res://vehicles/cars/road_gt.tscn").Instantiate<RigidBody3D>();
        body.Name = id;
        body.ProcessMode = Node.ProcessModeEnum.Pausable;
        body.CollisionLayer = 2;
        body.CollisionMask = 3;
        body.ContactMonitor = true;
        body.MaxContactsReported = 8;
        body.Transform = pose;
        var visual = body.GetNode<VehicleVisual>("Visual");
        if (isPlayer) visual.UsePlayerRenderLayer();
        parent.AddChild(body);
        visual.ApplyPaint(color);
        body.AddChild(new EngineAudio { Name = "EngineSound", UnitSize = isPlayer ? 10f : 2f, VolumeDb = -6f });
        return new VehicleHandle(id, body);
    }
}
