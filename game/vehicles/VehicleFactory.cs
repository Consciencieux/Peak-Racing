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
        body.Transform = pose;
        body.Set("arcade_pedals", isPlayer);
        parent.AddChild(body);
        if (body.GetNodeOrNull<VehicleVisual>("Visual") is VehicleVisual visual)
            visual.ApplyPaint(color);
        var sound = GD.Load<PackedScene>("res://addons/gevp/scenes/engine_sound.tscn").Instantiate<AudioStreamPlayer3D>();
        sound.Set("vehicle", body);
        if (!isPlayer) sound.UnitSize = 2;
        body.AddChild(sound);
        return new VehicleHandle(id, body);
    }
}
