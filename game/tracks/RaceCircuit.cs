using System.Text.Json;
using Godot;
using Racing.Core.Tracks;
using NVector3 = System.Numerics.Vector3;

namespace Racing.Game.Tracks;

public partial class RaceCircuit : Node3D
{
    [Export(PropertyHint.File, "*.json")] private string routePath = "";

    public LoopTrack Track { get; private set; } = null!;

    public override void _Ready()
    {
        using var route = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(routePath));
        JsonElement geometry = route.RootElement;
        var points = geometry.GetProperty("centerline").EnumerateArray()
            .Select(point => new NVector3(point[0].GetSingle(), point[1].GetSingle(), point[2].GetSingle()));
        Track = new LoopTrack(points, geometry.GetProperty("width").GetSingle());

        foreach (MeshInstance3D mesh in GetNode("Course").FindChildren("*", nameof(MeshInstance3D), owned: false))
            AddCollision(mesh);
        AddFinishLine();
    }

    private static void AddCollision(MeshInstance3D mesh)
    {
        string name = mesh.Name.ToString();
        string type = name.Split('_', 2)[0];
        if (type == "Scenery")
        {
            if (name.Contains("grass", StringComparison.OrdinalIgnoreCase)) type = "Grass";
            else if (name.Contains("kerb", StringComparison.OrdinalIgnoreCase) ||
                     name.Contains("curb", StringComparison.OrdinalIgnoreCase)) type = "Kerb";
        }
        string? surface = type switch
        {
            "Road" or "PitLane" or "Runoff" => "Road",
            "Kerb" or "Gravel" => "Dirt",
            "Grass" => "Grass",
            "Wall" => "",
            _ => null
        };
        if (surface is null || mesh.Mesh is not { } geometry) return;

        var shape = geometry.CreateTrimeshShape();
        shape.BackfaceCollision = type == "Wall";
        var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
        if (surface.Length > 0) body.AddToGroup(surface);
        if (type is "Road" or "Kerb") body.AddToGroup("LegalSurface");
        if (type == "PitLane") body.AddToGroup("PitLane");
        if (type == "Wall") body.AddToGroup("Wall");
        body.AddChild(new CollisionShape3D { Shape = shape });
        mesh.AddChild(body);
    }

    private void AddFinishLine()
    {
        const int columns = 18;
        var paint = Image.CreateEmpty(columns, 2, false, Image.Format.Rgba8);
        Color light = new("e2e1d2"), dark = new("242725");
        for (int x = 0; x < columns; x++)
        {
            paint.SetPixel(x, 0, x % 2 == 0 ? light : dark);
            paint.SetPixel(x, 1, x % 2 == 0 ? dark : light);
        }
        paint.GenerateMipmaps();

        Vector3 forward = TrackCoordinates.ToGodot(Track.DirectionAt(0));
        Vector3 start = TrackCoordinates.ToGodot(Track.PointAt(0));
        AddChild(new MeshInstance3D
        {
            Name = "FinishLine",
            Mesh = new PlaneMesh { Size = new Vector2(Track.Width - 0.4f, 0.7f) },
            Transform = new Transform3D(Basis.LookingAt(forward, Vector3.Up), start + Vector3.Up * 0.012f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = ImageTexture.CreateFromImage(paint),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps,
                Roughness = 0.9f
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }
}
