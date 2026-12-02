using Godot;
using Racing.Core.Tracks;
using NVector3 = System.Numerics.Vector3;

namespace Racing.Game.Tracks;

public static class CircuitFactory
{
    private const float SurfaceHeight = 0.035f;

    public static LoopTrack Create()
    {
        Vector3[] anchors =
        [
            new(60, 0, 20), new(60, 0, -45), new(54, 0, -72), new(32, 0, -90),
            new(-12, 0, -94), new(-44, 0, -84), new(-58, 0, -62), new(-60, 0, -15),
            new(-60, 0, 45), new(-50, 0, 76), new(-26, 0, 90), new(24, 0, 92),
            new(48, 0, 80), new(60, 0, 54)
        ];
        var points = new List<NVector3>();
        const int subdivisions = 8;
        for (int i = 0; i < anchors.Length; i++)
        {
            Vector3 a = anchors[(i - 1 + anchors.Length) % anchors.Length];
            Vector3 b = anchors[i];
            Vector3 c = anchors[(i + 1) % anchors.Length];
            Vector3 d = anchors[(i + 2) % anchors.Length];
            for (int j = 0; j < subdivisions; j++)
            {
                float t = (float)j / subdivisions;
                Vector3 p = b.CubicInterpolate(c, a, d, t);
                points.Add(ToNumerics(p));
            }
        }
        return new LoopTrack(points, 12.0f);
    }

    public static void Build(Node3D world, LoopTrack track)
    {
        var env = new WorldEnvironment();
        var sky = new ProceduralSkyMaterial { SkyTopColor = new Color("6b9cbe"), SkyHorizonColor = new Color("d3e1de"), GroundBottomColor = new Color("495746"), GroundHorizonColor = new Color("b0b6a3") };
        env.Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.8f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        world.AddChild(env);
        world.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-48, -35, 0), LightEnergy = 1.1f, ShadowEnabled = true });

        var grass = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        grass.AddToGroup("Grass");
        grass.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(600, 0.2f, 600) }, Position = new Vector3(0, -0.13f, 0) });
        grass.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(600, 0.2f, 600) }, Position = new Vector3(0, -0.13f, 0), MaterialOverride = Material("596e4a") });
        world.AddChild(grass);

        float halfWidth = track.Width / 2;
        AddSurface(world, MakeStrip(track, -halfWidth, halfWidth, SurfaceHeight, "333940"), "Asphalt", "Road");
        AddSurface(world, MakeStrip(track, -halfWidth - 1, -halfWidth, SurfaceHeight, "988366"), "LeftShoulder", "Dirt");
        AddSurface(world, MakeStrip(track, halfWidth, halfWidth + 1, SurfaceHeight, "988366"), "RightShoulder", "Dirt");
        world.AddChild(MakeStrip(track, -halfWidth + 0.12f, -halfWidth + 0.20f, SurfaceHeight + 0.02f, "e8e9df"));
        world.AddChild(MakeStrip(track, halfWidth - 0.20f, halfWidth - 0.12f, SurfaceHeight + 0.02f, "e8e9df"));

        Vector3 start = ToGodot(track.PointAt(0));
        Vector3 forward = ToGodot(track.DirectionAt(0));
        Vector3 right = forward.Cross(Vector3.Up).Normalized();
        int tileCount = Mathf.CeilToInt(track.Width);
        float tileWidth = track.Width / tileCount;
        for (int i = 0; i < tileCount; i++)
        {
            var tile = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(tileWidth, 0.012f, 0.7f) },
                MaterialOverride = Material(i % 2 == 0 ? "f4f3e9" : "242a30"),
                Position = start + right * (-halfWidth + (i + 0.5f) * tileWidth) + Vector3.Up * (SurfaceHeight + 0.025f),
                Rotation = new Vector3(0, Mathf.Atan2(-forward.X, -forward.Z), 0)
            };
            world.AddChild(tile);
        }
        for (int i = 0; i < track.Count; i += 3)
        {
            Vector3 center = ToGodot(track.Points[i]);
            Vector3 direction = ToGodot(track.DirectionAt(track.DistanceAt(i)));
            Vector3 side = direction.Cross(Vector3.Up).Normalized();
            foreach (int sign in new[] { -1, 1 })
            {
                var post = new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.12f, 0.85f, 0.12f) },
                    Position = center + side * sign * (halfWidth + 2.5f) + Vector3.Up * 0.4f,
                    MaterialOverride = Material(i % 2 == 0 ? "eeeee6" : "d45b47")
                };
                world.AddChild(post);
            }
        }
    }

    private static void AddSurface(Node3D world, MeshInstance3D visual, string name, string surface)
    {
        var body = new StaticBody3D { Name = name, CollisionLayer = 1, CollisionMask = 0 };
        body.AddToGroup(surface);
        body.AddChild(visual);
        body.AddChild(new CollisionShape3D { Shape = visual.Mesh.CreateTrimeshShape() });
        world.AddChild(body);
    }

    private static MeshInstance3D MakeStrip(LoopTrack track, float left, float right, float height, string color)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < track.Count; i++)
        {
            int next = (i + 1) % track.Count;
            Vector3 p = ToGodot(track.Points[i]);
            Vector3 q = ToGodot(track.Points[next]);
            Vector3 sideP = ToGodot(track.DirectionAt(track.DistanceAt(i))).Cross(Vector3.Up).Normalized();
            Vector3 sideQ = ToGodot(track.DirectionAt(track.DistanceAt(next))).Cross(Vector3.Up).Normalized();
            Vector3 a = p + sideP * left + Vector3.Up * height, b = p + sideP * right + Vector3.Up * height;
            Vector3 c = q + sideQ * left + Vector3.Up * height, d = q + sideQ * right + Vector3.Up * height;
            foreach (Vector3 v in new[] { a, c, b, b, c, d }) { tool.SetNormal(Vector3.Up); tool.AddVertex(v); }
        }
        var mat = Material(color);
        mat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        return new MeshInstance3D { Mesh = tool.Commit(), MaterialOverride = mat };
    }

    private static StandardMaterial3D Material(string color) => new() { AlbedoColor = new Color(color), Roughness = 0.9f };
    public static Vector3 ToGodot(NVector3 v) => new(v.X, v.Y, v.Z);
    public static NVector3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);
}
