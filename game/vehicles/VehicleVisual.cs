using Godot;

namespace Racing.Game.Vehicles;

public partial class VehicleVisual : Node3D
{
    private const uint VehicleRenderLayer = 1u << 1;
    private readonly List<StandardMaterial3D> paintMaterials = [];
    private readonly List<(StandardMaterial3D Material, float FullBrakeEnergy)> brakeMaterials = [];
    private readonly List<(Node3D Wheel, Node3D CaliperMount)> suspension = [];
    private RigidBody3D body = null!;
    private Node3D chaseAnchor = null!;
    private Node3D hoodAnchor = null!;
    private Node3D bumperAnchor = null!;
    private float displayedBrake = -1;
    private bool bound;

    public override void _Ready()
    {
        body = GetParent<RigidBody3D>();
        ProcessPriority = 1;
        chaseAnchor = GetNode<Node3D>("CameraChase");
        hoodAnchor = GetNode<Node3D>("CameraHood");
        bumperAnchor = GetNode<Node3D>("CameraBumper");
        CallDeferred(nameof(SetupVisual));
    }

    public void SetupVisual()
    {
        if (bound)
            return;
        bound = true;
        CollectMaterials(GetNode("Model"));
        BindWheels();
        EnhancePaint();
        UpdateBrakeLights();
    }

    public void ApplyPaint(Color color)
    {
        if (!bound)
            SetupVisual();
        foreach (StandardMaterial3D paint in paintMaterials)
            paint.AlbedoColor = color;
    }

    public override void _Process(double delta)
    {
        foreach (var (wheel, caliperMount) in suspension)
        {
            caliperMount.Position = wheel.Position;
            caliperMount.Rotation = new Vector3(0, 0, wheel.Rotation.Z);
        }
        UpdateBrakeLights();
    }

    private void UpdateBrakeLights()
    {
        float glow = Mathf.Clamp(body.Get("brake_amount").AsSingle(), 0, 1);
        if (glow == displayedBrake) return;
        displayedBrake = glow;
        foreach (var (brake, fullBrakeEnergy) in brakeMaterials)
        {
            brake.EmissionEnabled = glow > 0.05f;
            brake.EmissionEnergyMultiplier = fullBrakeEnergy * glow;
        }
    }

    public Node3D GetCameraAnchor(int mode) => mode switch
    {
        1 => hoodAnchor,
        2 => bumperAnchor,
        _ => chaseAnchor
    };

    private void BindWheels()
    {
        Node model = GetNode("Model");
        BindWheel(model, "WheelFrontLeft", "FrontLeftWheel", "wheel_FL", "caliper_FL");
        BindWheel(model, "WheelFrontRight", "FrontRightWheel", "wheel_FR", "caliper_FR");
        BindWheel(model, "WheelRearLeft", "RearLeftWheel", "wheel_RL", "caliper_RL");
        BindWheel(model, "WheelRearRight", "RearRightWheel", "wheel_RR", "caliper_RR");
    }

    private void BindWheel(Node model, string rayName, string mountName, string wheelName, string caliperName)
    {
        var ray = body.GetNode<RayCast3D>(rayName);
        var mount = ray.GetNode<Node3D>(mountName);
        var wheel = RequirePart(model, wheelName);
        var caliper = RequirePart(model, caliperName);

        // 保留模型的轮毂朝向和卡钳偏移。射线再施加外倾角和转向。
        Transform3D toChassis = body.GlobalTransform.AffineInverse();
        Transform3D wheelPose = toChassis * wheel.GlobalTransform;
        Transform3D caliperPose = toChassis * caliper.GlobalTransform;
        wheelPose.Origin -= ray.Position;
        caliperPose.Origin -= ray.Position;
        wheel.Reparent(mount, false);
        wheel.Transform = wheelPose;

        var caliperMount = new Node3D { Name = "CaliperMount", Position = mount.Position };
        ray.AddChild(caliperMount);
        caliper.Reparent(caliperMount, false);
        caliper.Transform = caliperPose;
        suspension.Add((mount, caliperMount));
    }

    private void CollectMaterials(Node root)
    {
        foreach (Node child in root.GetChildren())
            CollectMaterials(child);
        if (root is not MeshInstance3D mesh || mesh.Mesh == null)
            return;
        mesh.Layers = VehicleRenderLayer;
        int surfaces = mesh.Mesh.GetSurfaceCount();
        for (int i = 0; i < surfaces; i++)
        {
            var material = mesh.GetActiveMaterial(i) as StandardMaterial3D;
            if (material == null)
                continue;
            string name = material.ResourceName;
            if (string.Equals(name, "paint", StringComparison.OrdinalIgnoreCase))
            {
                var paint = (StandardMaterial3D)material.Duplicate();
                mesh.SetSurfaceOverrideMaterial(i, paint);
                paintMaterials.Add(paint);
            }
            else if (name is "light_rear" or "lens_red")
            {
                var brake = (StandardMaterial3D)material.Duplicate();
                brake.Emission = new Color(1f, 0.03f, 0.015f);
                mesh.SetSurfaceOverrideMaterial(i, brake);
                brakeMaterials.Add((brake, name == "light_rear" ? 5f : 2.2f));
            }
        }
    }

    private void EnhancePaint()
    {
        foreach (StandardMaterial3D paint in paintMaterials)
        {
            paint.Metallic = Mathf.Max(paint.Metallic, 0.65f);
            paint.Roughness = Mathf.Clamp(paint.Roughness, 0.18f, 0.35f);
            paint.ClearcoatEnabled = true;
            paint.Clearcoat = 0.65f;
            paint.ClearcoatRoughness = 0.12f;
        }
    }

    private static Node3D RequirePart(Node model, string name) =>
        model.FindChild(name, recursive: true, owned: false) as Node3D
            ?? throw new InvalidOperationException($"车型模型缺少部件 {name}。");
}
