using Godot;

namespace Racing.Game.Vehicles;

public static class VehicleFactory
{
    public static VehicleHandle Create(Node parent, string id, Transform3D pose, Color color, bool isPlayer)
    {
        var body = GD.Load<PackedScene>("res://addons/gevp/scenes/simcade_car.tscn").Instantiate<RigidBody3D>();
        body.Name = id;
        body.ProcessMode = Node.ProcessModeEnum.Pausable;
        body.CollisionLayer = 2;
        body.CollisionMask = 3;
        body.Transform = pose;
        body.Set("arcade_pedals", isPlayer);
        body.Set("use_steering_assists", isPlayer);
        var mesh = body.GetNode<MeshInstance3D>("Muscle");
        if (mesh.Mesh.SurfaceGetMaterial(0) is StandardMaterial3D original)
        {
            var paint = (StandardMaterial3D)original.Duplicate();
            paint.AlbedoColor = color;
            mesh.SetSurfaceOverrideMaterial(0, paint);
        }
        var sound = GD.Load<PackedScene>("res://addons/gevp/scenes/engine_sound.tscn").Instantiate<AudioStreamPlayer3D>();
        sound.Set("vehicle", body);
        if (!isPlayer) sound.UnitSize = 2;
        body.AddChild(sound);
        parent.AddChild(body);
        return new VehicleHandle(id, body);
    }
}
