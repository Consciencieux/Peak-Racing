using Godot;
using Racing.Core.Driving;
using Racing.Game.Controls;
using Racing.Game.Persistence;
using Racing.Game.Vehicles;

namespace Racing.Game.Tests;

public partial class VehicleRegression : Node
{
    private readonly List<string> failures = [];
    private RigidBody3D? car;
    private bool awaitingReset;

    public override void _Ready()
    {
        CheckDriveSlip();
        CheckTractionStep();
        CheckSteering();
        CheckStability();
        CheckCarAssembly();
        CheckCarTraction();
        if (!awaitingReset)
            Finish();
    }

    private void CheckCarAssembly()
    {
        var red = VehicleFactory.Create(this, "paint-a", Transform3D.Identity, new Color(0.8f, 0.1f, 0.1f), true);
        var blue = VehicleFactory.Create(this, "paint-b", new Transform3D(Basis.Identity, new Vector3(6, 0, 0)), new Color(0.1f, 0.2f, 0.8f), false);
        var redVisual = red.Body.GetNode<VehicleVisual>("Visual");
        var blueVisual = blue.Body.GetNode<VehicleVisual>("Visual");
        redVisual.SetupVisual();
        blueVisual.SetupVisual();
        redVisual.ApplyPaint(new Color(0.8f, 0.1f, 0.1f));
        blueVisual.ApplyPaint(new Color(0.1f, 0.2f, 0.8f));
        ExpectNear(red.Wheelbase, 2.7, "road_gt wheelbase matches the model", 0.01);
        Expect(red.HalfSize.Z > 1.5f && red.HalfSize.X > 0.7f, "road_gt collision spans the body");
        foreach ((string ray, string mount) in new[]
                 {
                     ("WheelFrontLeft", "FrontLeftWheel"), ("WheelFrontRight", "FrontRightWheel"),
                     ("WheelRearLeft", "RearLeftWheel"), ("WheelRearRight", "RearRightWheel")
                 })
        {
            var wheel = red.Body.GetNode<RayCast3D>(ray);
            Expect(wheel.GetNode(mount).GetChildCount() > 0, $"{ray} has a bound wheel node");
        }
        Expect(redVisual.GetCameraAnchor(0) != null && redVisual.GetCameraAnchor(1) != null && redVisual.GetCameraAnchor(2) != null,
            "camera anchors exist on the formal car");
        Expect(PaintOf(red.Body) != PaintOf(blue.Body), "paint materials are independent per car");
        red.Body.GetNode<AudioStreamPlayer3D>("EngineSound").Stop();
        blue.Body.GetNode<AudioStreamPlayer3D>("EngineSound").Stop();
        red.Body.QueueFree();
        blue.Body.QueueFree();
    }

    private static Color PaintOf(Node root)
    {
        if (root is MeshInstance3D mesh && mesh.Mesh != null)
        {
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                if (mesh.GetActiveMaterial(i) is StandardMaterial3D { ResourceName: var name } paint
                    && string.Equals(name, "paint", StringComparison.OrdinalIgnoreCase))
                    return paint.AlbedoColor;
            }
        }
        foreach (Node child in root.GetChildren())
        {
            Color color = PaintOf(child);
            if (color.A > 0)
                return color;
        }
        return Colors.Transparent;
    }

    private void CheckDriveSlip()
    {
        var script = GD.Load<GDScript>("res://addons/gevp/scripts/wheel.gd");
        const double forward = 10.0 / 21.0;
        ExpectNear(Call(script, "drive_slip_ratio", -20.0, 30.0, 1.0), forward, "forward drive slip");
        ExpectNear(Call(script, "drive_slip_ratio", 20.0, -30.0, -1.0), forward, "reverse drive slip");
        ExpectNear(Call(script, "drive_slip_ratio", -20.0, 10.0, 1.0), 0, "forward brake lockup");
        ExpectNear(Call(script, "drive_slip_ratio", 20.0, -10.0, -1.0), 0, "reverse brake lockup");
        ExpectNear(Call(script, "drive_slip_ratio", -0.2, 0.5, 1.0), 0.06, "small wheel-speed difference near standstill");
        ExpectNear(Call(script, "drive_slip_ratio", 0.2, -0.5, -1.0), 0.06, "the low-speed reference also applies in reverse");
        ExpectNear(Call(script, "travel_sign", -20.0, 1), 1, "forward travel sign");
        ExpectNear(Call(script, "travel_sign", 20.0, -1), -1, "reverse travel sign");
        ExpectNear(Call(script, "travel_sign", -0.5, -1), -1, "low-speed reverse gear");
        ExpectNear(Call(script, "travel_sign", 0.4, 1), 1, "low-speed forward gear");
    }

    private void CheckTractionStep()
    {
        var script = GD.Load<GDScript>("res://addons/gevp/scripts/vehicle.gd");
        var cutting = Step(script, 1, false, 10.0 / 21.0, true, 0.1);
        ExpectNear(cutting.Scale, 0.4, "traction cuts at 6/s");
        Expect(cutting.Cutting, "traction latches above 0.12");

        var recovered = Step(script, 0.4, true, 0, true, 0.1);
        ExpectNear(recovered.Scale, 0.55, "traction recovers at 1.5/s");
        Expect(!recovered.Cutting, "traction releases at or below 0.08");

        var holding = Step(script, 1, false, 0.10, true, 1);
        ExpectNear(holding.Scale, 1, "slip between thresholds does not start a cut");
        Expect(!holding.Cutting, "slip of 0.10 stays unlatched");

        var band = Step(script, 0, true, 0.10, true, 1);
        ExpectNear(band.Scale, 1 - 0.7 * 0.02 / 0.12, "latched band keeps a reduced target");
        Expect(band.Cutting, "slip of 0.10 stays latched until 0.08");
        ExpectNear(Step(script, 1, false, 1, true, 1).Scale, 0.30, "a sustained slip event retains some drive torque");

        var disabled = Step(script, 0.4, true, 0.5, false, 0.1);
        ExpectNear(disabled.Scale, 1, "disabled traction passes full drive");
        Expect(!disabled.Cutting, "disabled traction clears the latch");
        ExpectNear(Call(script, "limit_drive_torque", 10.0, 0.4), 4, "drive torque takes the traction scale");
        ExpectNear(Call(script, "limit_drive_torque", -10.0, 0.4), -10, "engine braking ignores the traction scale");
    }

    private void CheckSteering()
    {
        const float maxAngle = 40f * MathF.PI / 180f;
        var low = new SteeringFeedback(4, 0, maxAngle, true, 0);
        var high = low with { ForwardSpeedMps = 30 };
        var slowResponse = new SteeringController();
        var fastResponse = new SteeringController();
        Expect(fastResponse.Update(1, high, 2, 0.1) > slowResponse.Update(1, high, 0.5f, 0.1),
            "steering response changes how quickly lock builds");
        ExpectNear(fastResponse.Update(1, low, 2, 1), slowResponse.Update(1, low, 0.5f, 1),
            "steering response preserves low-speed lock");

        var left = new SteeringController();
        var right = new SteeringController();
        ExpectNear(left.Update(-1, high, 1, 0.1), -right.Update(1, high, 1, 0.1),
            "left and right match");
        var saturated = high with { FrontSlipRadians = -0.35f };
        float before = right.Update(1, high, 1, 0.1);
        float after = right.Update(1, saturated, 1, 0.1);
        Expect(after < before, "front tyre slip above the threshold unwinds steering");
        Expect(right.Update(1, high, 1, 0.1) > after, "steering can return when the front tyres regain grip");
        right.Update(1, high, 1, 3);
        Expect(right.Update(1, saturated, 1, 0.1) < 1, "front tyre slip releases a held full input");

        var sliding = high with { LateralSpeedMps = 12 };
        Expect(new SteeringController().Update(0, sliding, 1, 0.1) > 0, "centered input can countersteer");
        Expect(new SteeringController().Update(-1, sliding, 1, 0.1) <= 0, "countersteer yields to a held direction");
        ExpectNear(new SteeringController().Update(0, sliding with { Grounded = false }, 1, 0.1), 0,
            "airborne skips countersteer");
        ExpectNear(new SteeringController().Update(0, sliding with { ForwardSpeedMps = -30 }, 1, 0.1), 0,
            "reverse skips forward countersteer");
        ExpectNear(new SteeringController().Update(0.5f, low, 1, 2), MathF.Pow(0.5f, 1.5f),
            "partial input follows the GEVP steering curve");

        ExpectNear(PlayerDrivingInput.Steer(true, true, 0.8f), 0, "opposite keys cancel");
        ExpectNear(PlayerDrivingInput.Steer(false, false, 0.2f), 0.2, "the axis value is not deadzoned twice");
        ExpectNear(PlayerDrivingInput.Steer(true, false, 0.9f), -1, "a key takes priority over the stick");
    }

    private readonly record struct StabilityState(float Authority, float Accel);

    private void CheckStability()
    {
        var script = GD.Load<GDScript>("res://addons/gevp/scripts/vehicle.gd");
        Expect(new PlayerProfile().StabilityControl, "stability defaults on");
        const float wheelbase = 2.9f;
        float steer = 0.1f;
        float matchedYaw = 20f * MathF.Tan(steer) / wheelbase;
        var calm = Stability(script, 1, 20, 0, matchedYaw, steer, wheelbase, 0, true, true, 0.1);
        ExpectNear(calm.Accel, 0, "a matched corner does not add yaw");
        var slide = Stability(script, 1, 20, 8, 0, 0, wheelbase, 0, true, true, 0.1);
        ExpectNear(slide.Accel, 0, "slip without yaw error does not add yaw");
        var yawOnly = Stability(script, 1, 20, 0, 0.4, 0, wheelbase, 0, true, true, 0.1);
        ExpectNear(yawOnly.Accel, 0, "yaw error without slip does not add yaw");
        var understeer = Stability(script, 1, 20, 8, 0.2, steer, wheelbase, 0, true, true, 0.1);
        ExpectNear(understeer.Accel, 0, "stability does not add yaw during understeer");
        var spin = Stability(script, 1, 20, 8, 0.4, 0, wheelbase, 0, true, true, 0.1);
        ExpectNear(spin.Accel, -1.5, "a spinning slide is opposed at 1.5 rad/s^2");
        var highLockSpin = Stability(script, 1, 25, 5, 0.85, 14 * Math.PI / 180, wheelbase, 0, true, true, 0.1);
        ExpectNear(highLockSpin.Accel, -1.5, "full steering cannot request a yaw rate beyond grip");
        var slow = Stability(script, 1, 1, 8, 0.4, 0, wheelbase, 0, true, true, 0.1);
        ExpectNear(slow.Accel, 0, "low speed does not yaw-correct");
        var reverse = Stability(script, 1, -20, 8, 0.4, 0, wheelbase, 0, true, true, 0.1);
        ExpectNear(reverse.Accel, 0, "reverse does not use the forward yaw correction");
        var air = Stability(script, 1, 20, 8, 0.4, 0, wheelbase, 0, false, true, 0.1);
        ExpectNear(air.Accel, 0, "airborne stability stays off");
        var off = Stability(script, 1, 20, 8, 0.4, 0, wheelbase, 0, true, false, 0.1);
        ExpectNear(off.Accel, 0, "disabled stability adds no yaw");
        var brake = Stability(script, 1, 20, 8, 0.4, 0, wheelbase, 1, true, true, 0.1);
        ExpectNear(brake.Accel, 0, "handbrake suppresses stability");
        ExpectNear(brake.Authority, 0, "handbrake clears stability authority");
        var recover = Stability(script, 0, 20, 8, 0.4, 0, wheelbase, 0, true, true, 0.25);
        ExpectNear(recover.Authority, 0.5, "stability returns over half a second");
        ExpectNear(recover.Accel, -0.75, "returning authority scales the correction");
    }

    private StabilityState Stability(GDScript script, double authority, double forward, double lateral, double yaw, double steer, double wheelbase, double handbrake, bool grounded, bool enabled, double delta)
    {
        if (!script.HasMethod("step_stability"))
        {
            failures.Add("step_stability: missing");
            return new StabilityState(float.NaN, float.NaN);
        }
        const double lateralAccelerationLimit = 10.65;
        var state = script.Call("step_stability", authority, forward, lateral, yaw, steer, wheelbase,
            lateralAccelerationLimit, handbrake, grounded, enabled, delta).AsGodotDictionary();
        return new StabilityState(state["authority"].AsSingle(), state["acceleration"].AsSingle());
    }

    private void CheckCarTraction()
    {
        var floor = new StaticBody3D();
        floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(40, 2, 40) } });
        AddChild(floor);
        car = GD.Load<PackedScene>("res://vehicles/cars/road_gt.tscn").Instantiate<RigidBody3D>();
        car.Position = new Vector3(0, 1.0f, 0);
        car.CanSleep = false;
        AddChild(car);
        car.Set("steering_angle", 0.0);
        car.Set("steering_input", 1.0);
        car.Call("process_steering", 0.1);
        float maxSteer = car.Get("max_steering_angle").AsSingle();
        float step = Math.Min(maxSteer, 18f * MathF.PI / 180f);
        ExpectNear(car.Get("steering_angle").AsSingle(), step, "wheel actuator slews at 180 deg/s");
        car.Set("steering_angle", 0.0);
        car.Call("set_driver_command", 0.5, 0, 0, 0, 0, 0);
        car.Call("process_steering", 0.1);
        ExpectNear(car.Get("steering_angle").AsSingle(), -Math.Min(maxSteer * 0.5f, step), "normalized command reaches the wheel actuator");
        if (!car.HasMethod("set_assists"))
            failures.Add("set_assists: missing");
        if (car.Get("tcs_scale").VariantType == Variant.Type.Nil)
            failures.Add("tcs_scale: missing");
        if (failures.Count > 0)
            return;

        foreach (string name in new[] { "WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight" })
        {
            var wheel = car.GetNode<RayCast3D>(name);
            wheel.ForceRaycastUpdate();
            if (!wheel.IsColliding())
                failures.Add($"{name}: not grounded");
            float radius = wheel.Get("tire_radius").AsSingle();
            wheel.Set("local_velocity", new Vector3(0, 0, -20));
            wheel.Set("spin", 30.0 / radius);
        }
        car.Set("current_gear", 3);
        car.Set("motor_rpm", 5500.0);
        car.Set("throttle_input", 1.0);
        car.Set("torque_output", 500.0);
        car.Call("process_clutch", 0.1);
        ExpectNear(car.Get("tcs_scale").AsDouble(), 0.4, "grounded drive slip cuts traction");
        Expect(car.Get("tcs_cutting").AsBool(), "grounded drive slip latches traction");

        car.Set("throttle_input", 0.0);
        car.Call("process_clutch", 0.1);
        ExpectNear(car.Get("tcs_scale").AsDouble(), 0.55, "traction recovers after the driver lifts");
        Expect(!car.Get("tcs_active").AsBool(), "lifting ends the intervention");

        car.Set("current_gear", 0);
        car.Call("process_clutch", 0.1);
        ExpectNear(car.Get("tcs_scale").AsDouble(), 0.70, "traction continues to recover in neutral");
        ExpectNear(car.Get("clutch_torque").AsDouble(), 0.0, "neutral clears the previous clutch torque");

        car.Position = new Vector3(0, 40, 0);
        foreach (string name in new[] { "WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight" })
        {
            var wheel = car.GetNode<RayCast3D>(name);
            wheel.AddException(car);
            wheel.ForceRaycastUpdate();
            if (wheel.IsColliding())
                failures.Add($"{name}: still grounded after lifting the car");
        }
        car.Set("tcs_scale", 1.0);
        car.Set("tcs_cutting", false);
        car.Set("current_gear", 3);
        car.Set("motor_rpm", 5500.0);
        car.Set("throttle_input", 1.0);
        car.Call("process_clutch", 0.1);
        ExpectNear(car.Get("tcs_scale").AsDouble(), 1, "airborne tires do not cut drive");
        Expect(!car.Get("tcs_cutting").AsBool(), "airborne tires do not latch traction");

        var handle = new VehicleHandle("regression", car);
        handle.SetAssists(true, true, false, true);
        Expect(!car.Get("enable_tcs").AsBool(), "traction switch turns off");
        ExpectNear(car.Get("tcs_scale").AsDouble(), 1, "turning traction off restores drive");
        ExpectNear(car.Get("tcs_slip_engage").AsDouble(), 0.12, "turning traction off keeps the engage threshold");
        handle.SetAssists(true, true, true, true);
        Expect(car.Get("enable_tcs").AsBool(), "traction switch turns on");
        Expect(car.Get("enable_stability").AsBool(), "stability switch stays explicit");
        ExpectNear(car.Get("tcs_slip_release").AsDouble(), 0.08, "turning traction on keeps the release threshold");
        if (failures.Count > 0)
            return;

        car.Set("tcs_scale", 0.25);
        car.Set("tcs_cutting", true);
        handle.QueueReset(car.GlobalTransform);
        awaitingReset = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!awaitingReset || car == null || car.Get("reset_pending").AsBool())
            return;
        ExpectNear(car.Get("tcs_scale").AsDouble(), 1, "reset clears traction scale");
        Expect(!car.Get("tcs_cutting").AsBool(), "reset clears traction latch");
        awaitingReset = false;
        Finish();
        SetPhysicsProcess(false);
    }

    private readonly record struct TractionState(float Scale, bool Cutting);

    private TractionState Step(GDScript script, double scale, bool cutting, double slip, bool enabled, double delta)
    {
        if (!script.HasMethod("step_tcs"))
        {
            failures.Add("step_tcs: missing");
            return new TractionState(float.NaN, false);
        }
        var state = script.Call("step_tcs", scale, cutting, slip, enabled, delta).AsGodotDictionary();
        return new TractionState(state["scale"].AsSingle(), state["cutting"].AsBool());
    }

    private double Call(GDScript script, string method, params Variant[] args)
    {
        if (!script.HasMethod(method))
        {
            failures.Add($"{method}: missing");
            return double.NaN;
        }
        return script.Call(method, args).AsDouble();
    }

    private void ExpectNear(double actual, double expected, string action, double tolerance = 1e-4)
    {
        if (double.IsNaN(actual) || Math.Abs(actual - expected) > tolerance)
            failures.Add($"{action}: expected {expected:G6}, actual {actual}");
    }

    private void Expect(bool condition, string action)
    {
        if (!condition)
            failures.Add($"{action}: expected true");
    }

    private void Finish()
    {
        if (failures.Count == 0)
        {
            GD.Print("Vehicle regression checks passed");
            GetTree().Quit(0);
            return;
        }
        foreach (string failure in failures)
            GD.PrintErr(failure);
        GetTree().Quit(1);
    }
}
