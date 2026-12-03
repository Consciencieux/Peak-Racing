using Godot;
using Racing.Core.Tracks;
using NVector3 = System.Numerics.Vector3;

namespace Racing.Game.Tracks;

public static class CircuitFactory
{
    private const float SurfaceHeight = 0.035f;
    private const float AsphaltTileMeters = 3.0f;
    private const float GroundTileMeters = 2.0f;
    public const float ShoulderWidth = 1.0f;
    public const float GuardrailOffsetFromAsphalt = 3.25f;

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
        world.AddChild(GD.Load<PackedScene>("res://tracks/TrackPresentation.tscn").Instantiate());

        const float groundSpan = 600;
        var grass = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        grass.AddToGroup("Grass");
        grass.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(groundSpan, 0.2f, groundSpan) },
            Position = new Vector3(0, -0.13f, 0)
        });
        var grassMaterial = TrackMaterial("leafy_grass", "1k", 0.45f);
        grassMaterial.Uv1Scale = new Vector3(groundSpan / GroundTileMeters, groundSpan / GroundTileMeters, 1);
        grass.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(groundSpan, groundSpan) },
            Position = new Vector3(0, -0.03f, 0),
            MaterialOverride = grassMaterial
        });
        world.AddChild(grass);

        float halfWidth = track.Width / 2;
        var asphalt = TrackMaterial("asphalt_02", "2k", 0.7f);
        asphalt.AOEnabled = true;
        asphalt.AOTexture = LoadTexture("asphalt_02_arm_2k");
        asphalt.AOTextureChannel = BaseMaterial3D.TextureChannel.Red;
        var gravel = TrackMaterial("gravel_road", "1k", 0.6f);
        var paint = SolidMaterial("e8e9df", 0.85f);
        AddSurface(world, MakeStrip(track, -halfWidth, halfWidth, SurfaceHeight, asphalt, AsphaltTileMeters), "Asphalt", "Road");
        AddSurface(world, MakeStrip(track, -halfWidth - ShoulderWidth, -halfWidth, SurfaceHeight, gravel, GroundTileMeters), "LeftShoulder", "Dirt");
        AddSurface(world, MakeStrip(track, halfWidth, halfWidth + ShoulderWidth, SurfaceHeight, gravel, GroundTileMeters), "RightShoulder", "Dirt");
        world.AddChild(MakeStrip(track, -halfWidth + 0.12f, -halfWidth + 0.20f, SurfaceHeight + 0.02f, paint, 1));
        world.AddChild(MakeStrip(track, halfWidth - 0.20f, halfWidth - 0.12f, SurfaceHeight + 0.02f, paint, 1));

        Vector3 start = ToGodot(track.PointAt(0));
        Vector3 forward = ToGodot(track.DirectionAt(0));
        Vector3 right = forward.Cross(Vector3.Up).Normalized();
        AddStartGantry(world, new Transform3D(Basis.LookingAt(forward, Vector3.Up), start), halfWidth);
        AddGuardrails(world, track, halfWidth + GuardrailOffsetFromAsphalt);
        int tileCount = Mathf.CeilToInt(track.Width);
        float tileWidth = track.Width / tileCount;
        for (int i = 0; i < tileCount; i++)
        {
            var tile = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(tileWidth, 0.012f, 0.7f) },
                MaterialOverride = SolidMaterial(i % 2 == 0 ? "f4f3e9" : "242a30", 0.85f),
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
                    MaterialOverride = SolidMaterial(i % 2 == 0 ? "eeeee6" : "d45b47", 0.7f)
                };
                world.AddChild(post);
            }
        }
    }

    private static void AddStartGantry(Node3D world, Transform3D pose, float halfWidth)
    {
        var gantry = new StaticBody3D { Name = "StartGantry", Transform = pose, CollisionLayer = 1, CollisionMask = 0 };
        var steel = SolidMaterial("3c474a", 0.48f);
        float halfSpan = halfWidth + 2.2f;
        AddGantryPart(gantry, new Vector3(-halfSpan, 2.45f, 0), new Vector3(0.28f, 4.9f, 0.40f), steel);
        AddGantryPart(gantry, new Vector3(halfSpan, 2.45f, 0), new Vector3(0.28f, 4.9f, 0.40f), steel);
        AddGantryPart(gantry, new Vector3(0, 4.9f, 0), new Vector3(2 * halfSpan + 0.4f, 0.54f, 0.45f), steel);
        world.AddChild(gantry);
    }

    private static void AddGantryPart(StaticBody3D gantry, Vector3 position, Vector3 size, Material material)
    {
        gantry.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = material }, Position = position });
        gantry.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = position });
    }

    private static void AddGuardrails(Node3D world, LoopTrack track, float offset)
    {
        var barrier = new StaticBody3D { Name = "Guardrails", CollisionLayer = 1, CollisionMask = 0 };
        var rails = new List<Transform3D>();
        var posts = new List<Transform3D>();
        (float Start, float End)[] sections = [(72, 132), (174, 242), (342, 408), (460, 516)];
        foreach (var section in sections)
        {
            for (float along = section.Start; along < section.End; along += 4)
            {
                Vector3 from = VergePoint(track, along, offset);
                Vector3 to = VergePoint(track, Math.Min(along + 4, section.End), offset);
                Vector3 span = to - from;
                float length = span.Length() + 0.06f;
                var basis = Basis.LookingAt(span.Normalized(), Vector3.Up);
                Vector3 position = (from + to) / 2 + Vector3.Up * 0.66f;
                rails.Add(new Transform3D(new Basis(basis.X, basis.Y, basis.Z * length), position));
                posts.Add(new Transform3D(basis, from + Vector3.Up * 0.38f));
                barrier.AddChild(new CollisionShape3D
                {
                    Shape = new BoxShape3D { Size = new Vector3(0.26f, 0.68f, length) },
                    Transform = new Transform3D(basis, position - Vector3.Up * 0.13f)
                });
            }
        }

        var galvanized = SolidMaterial("9da9aa", 0.4f);
        galvanized.Metallic = 0.62f;
        AddInstances(barrier, new BoxMesh { Size = new Vector3(0.26f, 0.30f, 1), Material = galvanized }, rails);
        AddInstances(barrier, new BoxMesh { Size = new Vector3(0.13f, 0.76f, 0.16f), Material = SolidMaterial("51595a", 0.65f) }, posts);
        world.AddChild(barrier);
    }

    private static Vector3 VergePoint(LoopTrack track, float along, float offset)
    {
        Vector3 side = ToGodot(track.DirectionAt(along)).Cross(Vector3.Up).Normalized();
        return ToGodot(track.PointAt(along)) + side * offset;
    }

    private static void AddInstances(Node3D parent, Mesh mesh, IReadOnlyList<Transform3D> transforms)
    {
        var instances = new MultiMesh { Mesh = mesh, TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, InstanceCount = transforms.Count };
        for (int index = 0; index < transforms.Count; index++)
            instances.SetInstanceTransform(index, transforms[index]);
        parent.AddChild(new MultiMeshInstance3D { Multimesh = instances });
    }

    private static void AddSurface(Node3D world, MeshInstance3D visual, string name, string surface)
    {
        var body = new StaticBody3D { Name = name, CollisionLayer = 1, CollisionMask = 0 };
        body.AddToGroup(surface);
        body.AddChild(visual);
        body.AddChild(new CollisionShape3D { Shape = visual.Mesh.CreateTrimeshShape() });
        world.AddChild(body);
    }

    private static MeshInstance3D MakeStrip(LoopTrack track, float left, float right, float height, Material material, float tileMeters)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        // Fit a whole number of repeats around the loop, with the last face ending at the first texture sample.
        float repeatCount = Math.Max(1, MathF.Round(track.Length / tileMeters));
        float repeatsPerMeter = repeatCount / track.Length;
        for (int i = 0; i < track.Count; i++)
        {
            int next = (i + 1) % track.Count;
            float distance = track.DistanceAt(i);
            float nextDistance = next == 0 ? track.Length : track.DistanceAt(next);
            Vector3 p = ToGodot(track.Points[i]);
            Vector3 q = ToGodot(track.Points[next]);
            Vector3 sideP = ToGodot(track.DirectionAt(distance)).Cross(Vector3.Up).Normalized();
            Vector3 sideQ = ToGodot(track.DirectionAt(next == 0 ? 0 : nextDistance)).Cross(Vector3.Up).Normalized();
            Vector3 a = p + sideP * left + Vector3.Up * height;
            Vector3 b = p + sideP * right + Vector3.Up * height;
            Vector3 c = q + sideQ * left + Vector3.Up * height;
            Vector3 d = q + sideQ * right + Vector3.Up * height;
            float u0 = left / tileMeters;
            float u1 = right / tileMeters;
            float v0 = distance * repeatsPerMeter;
            float v1 = next == 0 ? repeatCount : nextDistance * repeatsPerMeter;
            AddTexturedVertex(tool, a, u0, v0);
            AddTexturedVertex(tool, c, u0, v1);
            AddTexturedVertex(tool, b, u1, v0);
            AddTexturedVertex(tool, b, u1, v0);
            AddTexturedVertex(tool, c, u0, v1);
            AddTexturedVertex(tool, d, u1, v1);
        }
        tool.GenerateNormals();
        tool.GenerateTangents();
        var mesh = tool.Commit();
        return new MeshInstance3D { Mesh = mesh, MaterialOverride = material };
    }

    private static void AddTexturedVertex(SurfaceTool tool, Vector3 position, float across, float along)
    {
        tool.SetNormal(Vector3.Up);
        tool.SetUV(new Vector2(across, along));
        tool.AddVertex(position);
    }

    private static StandardMaterial3D TrackMaterial(string name, string resolution, float normalScale)
    {
        var mat = new StandardMaterial3D
        {
            Roughness = 0.95f,
            Metallic = 0f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            AlbedoTexture = LoadTexture($"{name}_diff_{resolution}"),
            NormalEnabled = true,
            NormalScale = normalScale,
            NormalTexture = LoadTexture($"{name}_nor_gl_{resolution}"),
            RoughnessTexture = LoadTexture($"{name}_rough_{resolution}"),
            RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Red
        };
        return mat;
    }

    private static Texture2D LoadTexture(string name) => GD.Load<Texture2D>($"res://assets/materials/track/{name}.jpg");

    private static StandardMaterial3D SolidMaterial(string color, float roughness) =>
        new() { AlbedoColor = new Color(color), Roughness = roughness };

    public static Vector3 ToGodot(NVector3 v) => new(v.X, v.Y, v.Z);
    public static NVector3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);
}
