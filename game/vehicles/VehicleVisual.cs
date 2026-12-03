using Godot;
using Racing.Core.Driving;

namespace Racing.Game.Vehicles;

public enum DrivingView { Chase, Cockpit, Hood, Bumper }

public partial class VehicleVisual : Node3D
{
    public const uint PlayerRenderLayer = 1u << 2;
    private const uint VehicleRenderLayer = 1u << 1;
    private const float SteeringWheelTurns = 2.5f;
    [Export] private StandardMaterial3D paintTemplate = null!;
    [Export] private StandardMaterial3D rearLampTemplate = null!;
    [Export] private MeshInstance3D rearLampMesh = null!;
    [Export] private int rearLampSurface;
    [Export] private MeshInstance3D reverseLampMesh = null!;
    [Export] private Node3D steeringWheel = null!;
    [Export] private Label3D instrument = null!;
    [Export] private MeshInstance3D mirror = null!;
    [Export] public Marker3D RearViewAnchor { get; private set; } = null!;
    private readonly List<(Node3D Wheel, Node3D CaliperMount)> suspension = [];
    private RigidBody3D body = null!;
    private Node3D chaseAnchor = null!;
    private Node3D cockpitAnchor = null!;
    private Node3D hoodAnchor = null!;
    private Node3D bumperAnchor = null!;
    private StandardMaterial3D paint = null!;
    private StandardMaterial3D rearLamp = null!;
    private StandardMaterial3D reverseLamp = null!;
    private Basis steeringWheelRest;
    private uint renderLayer = VehicleRenderLayer;
    private float maxSteer;
    private float displayedBrake = -1;
    private bool bound;

    public override void _Ready()
    {
        body = GetParent<RigidBody3D>();
        ProcessPriority = 1;
        chaseAnchor = GetNode<Node3D>("CameraChase");
        cockpitAnchor = GetNode<Node3D>("CameraCockpit");
        hoodAnchor = GetNode<Node3D>("CameraHood");
        bumperAnchor = GetNode<Node3D>("CameraBumper");
        CallDeferred(nameof(SetupVisual));
    }

    public void SetupVisual()
    {
        if (bound)
            return;
        bound = true;
        paint = (StandardMaterial3D)paintTemplate.Duplicate();
        BindPaint(GetNode("Model"));
        rearLamp = (StandardMaterial3D)rearLampTemplate.Duplicate();
        rearLampMesh.SetSurfaceOverrideMaterial(rearLampSurface, rearLamp);
        reverseLamp = (StandardMaterial3D)reverseLampMesh.MaterialOverride;
        reverseLampMesh.Layers = renderLayer;
        GetNode<MeshInstance3D>("ReverseLampRight").Layers = renderLayer;
        steeringWheelRest = steeringWheel.Basis;
        maxSteer = body.Get("max_steering_angle").AsSingle();
        BindWheels();
        UpdateLights();
    }

    public void ApplyPaint(Color color)
    {
        if (!bound)
            SetupVisual();
        paint.AlbedoColor = color;
    }

    internal void UsePlayerRenderLayer() => renderLayer = PlayerRenderLayer;

    public void ConnectMirror(Texture2D image)
    {
        mirror.MaterialOverride = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoTexture = image,
            Uv1Scale = new Vector3(-1, 1, 1),
            Uv1Offset = Vector3.Right
        };
        mirror.Show();
    }

    public void ShowInstruments(bool visible, VehicleState state)
    {
        instrument.Visible = visible;
        if (!visible) return;
        string gear = state.Gear < 0 ? "R" : state.Gear == 0 ? "N" : state.Gear.ToString();
        instrument.Text = $"{gear}    {Mathf.RoundToInt(Math.Abs(state.ForwardSpeed) * 3.6f)} km/h\n{Mathf.RoundToInt(state.EngineRpm)} rpm";
    }

    public override void _Process(double delta)
    {
        if (!bound) return;
        foreach (var (wheel, caliperMount) in suspension)
        {
            caliperMount.Position = wheel.Position;
            caliperMount.Rotation = new Vector3(0, 0, wheel.Rotation.Z);
        }
        UpdateLights();
        if (maxSteer > 0)
        {
            float steer = body.Get("steering_angle").AsSingle() / maxSteer;
            steeringWheel.Basis = steeringWheelRest * new Basis(Vector3.Up, steer * SteeringWheelTurns * Mathf.Pi);
        }
    }

    private void UpdateLights()
    {
        float glow = Mathf.Clamp(body.Get("brake_amount").AsSingle(), 0, 1);
        if (glow != displayedBrake)
        {
            displayedBrake = glow;
            rearLamp.EmissionEnergyMultiplier = Mathf.Lerp(rearLampTemplate.EmissionEnergyMultiplier, 5, glow);
        }
        reverseLamp.EmissionEnabled = body.Get("current_gear").AsInt32() == -1;
    }

    public Node3D GetCameraAnchor(DrivingView mode) => mode switch
    {
        DrivingView.Cockpit => cockpitAnchor,
        DrivingView.Hood => hoodAnchor,
        DrivingView.Bumper => bumperAnchor,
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

    private void BindPaint(Node root)
    {
        foreach (Node child in root.GetChildren())
            BindPaint(child);
        if (root is not MeshInstance3D mesh || mesh.Mesh == null)
            return;
        mesh.Layers = renderLayer;
        int surfaces = mesh.Mesh.GetSurfaceCount();
        for (int i = 0; i < surfaces; i++)
        {
            if (mesh.GetActiveMaterial(i) == paintTemplate)
                mesh.SetSurfaceOverrideMaterial(i, paint);
        }
    }

    private static Node3D RequirePart(Node model, string name) =>
        model.FindChild(name, recursive: true, owned: false) as Node3D
            ?? throw new InvalidOperationException($"车型模型缺少部件 {name}。");
}
