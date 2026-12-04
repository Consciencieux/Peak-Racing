using Racing.Core.Driving;
using Godot;
using Racing.Core.Racing;
using Racing.Core.Tracks;
using Racing.Game.Tracks;
using Racing.Game.Vehicles;
using static Racing.Game.Tracks.TrackCoordinates;

namespace Racing.Game.Racing;

/// <summary>
/// Reads an exported policy and chooses the same steer and pedals a person would hold.
/// The player driving input turns that choice into the car command.
/// </summary>
internal sealed class PolicyDriver
{
    private readonly DriverModel model;
    private readonly ComputerDriver? expert;
    public bool Keyboard => model.Keyboard;

    private readonly LoopTrack track;
    private readonly VehicleHandle car;
    private readonly RayCast3D[] wheels;
    private readonly int[] slots;
    private readonly Queue<float[]> history = new();
    private readonly float halfWidth;
    private readonly float redline;
    private readonly float topGear;
    private readonly float mechanicalAngle;
    private readonly float goal;
    private readonly float limit;
    private readonly RouteMemory route = new();
    private Vector3 previousVelocity;
    private Vector2 lastAction;
    private Vector2 held;
    private DriverView? view;
    private readonly Queue<byte[]> images = new();
    private int ticksHeld = DriverModel.Repeat;

    public PolicyDriver(DriverModel model, LoopTrack track, VehicleHandle car, int laps, int fieldSize, ComputerDriver? expert)
    {
        this.model = model;
        this.expert = expert;
        this.track = track;
        this.car = car;
        slots = new int[DriverModel.OpponentSlots];
        Array.Fill(slots, -1);
        for (int index = 1, slot = 0; index < fieldSize && slot < slots.Length; index++, slot++)
            slots[slot] = index;
        halfWidth = track.Width / 2;
        mechanicalAngle = car.Body.Get("max_steering_angle").AsSingle();
        redline = car.Body.Get("max_rpm").AsSingle();
        topGear = car.Body.Get("gear_ratios").AsGodotArray().Count;
        wheels = new[] { "WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight" }
            .Select(name => car.Body.GetNode<RayCast3D>(name)).ToArray();
        goal = laps * track.Length;
        limit = Math.Max(120, goal / 8);
    }

    public Vector2 Directions(IReadOnlyList<VehicleHandle> cars, TrafficCar[] field, RaceRules rules,
        DriverCommand previous, bool establish, Camera3D camera)
    {
        if (establish) route.Establish(rules.Get(car.Id).Distance);
        else route.Advance(rules.Get(car.Id).Distance);
        if (ticksHeld >= DriverModel.Repeat)
        {
            Vector2 baseline = ExpertInput(field, previous);
            float[] observation = model.Vision ? Capture(camera) : Encode(cars, field, rules, establish ? 0 : ticksHeld, baseline);
            Vector2 action = model.Actor.Evaluate(observation);
            held = expert == null ? action : (baseline + action * model.ResidualScale).Clamp(-Vector2.One, Vector2.One);
            lastAction = held;
            ticksHeld = 0;
        }
        ticksHeld++;
        return held;
    }

    private float[] Capture(Camera3D camera)
    {
        view ??= new DriverView(camera.GetParent());
        view.Camera.GlobalTransform = camera.GlobalTransform;
        view.Camera.Fov = camera.Fov;
        var rgb = view.Capture();
        if (images.Count == DriverView.Frames) images.Dequeue();
        images.Enqueue(rgb);
        while (images.Count < DriverView.Frames) images.Enqueue(rgb);
        int plane = DriverView.Width * DriverView.Height;
        var tensor = new float[plane * 3 * DriverView.Frames];
        int offset = 0;
        foreach (var frame in images)
        {
            for (int i = 0; i < plane; i++)
                for (int channel = 0; channel < 3; channel++)
                    tensor[offset + channel * plane + i] = frame[3 * i + channel];
            offset += 3 * plane;
        }
        return tensor;
    }

    private Vector2 ExpertInput(TrafficCar[] field, DriverCommand previous)
    {
        if (expert == null) return Vector2.Zero;
        var target = expert.Drive(track, car, field, 0, (float)DriverModel.Repeat / DriverModel.PhysicsHz, false).Clamped();
        // The residual uses the same input conversion as the training expert.
        float pedal = target.Throttle - target.Brake;
        if (car.ReadState().Gear < 0) pedal = 1;
        else if (pedal > 0) pedal = MathF.Sqrt(pedal);
        if (!Keyboard) return new Vector2(target.Steering, pedal);

        float steer = Math.Abs(target.Steering) < 0.02f ? 0 : Math.Sign(target.Steering - previous.Steering);
        return new Vector2(steer, MathF.Round(pedal, MidpointRounding.AwayFromZero));
    }

    private float[] Encode(IReadOnlyList<VehicleHandle> cars, TrafficCar[] field, RaceRules rules, int elapsedTicks, Vector2 baseline)
    {
        RigidBody3D body = car.Body;
        Basis inverse = body.GlobalBasis.Inverse();
        Vector3 velocity = inverse * body.LinearVelocity;
        Vector3 angular = inverse * body.AngularVelocity;
        Vector3 acceleration = elapsedTicks == 0
            ? Vector3.Zero
            : inverse * (body.LinearVelocity - previousVelocity) * DriverModel.PhysicsHz / elapsedTicks;
        previousVelocity = body.LinearVelocity;
        TrackProjection own = field[0].Track;
        Vector2 tangent = Heading(inverse * ToGodot(track.DirectionAt(own.Along)));
        var state = car.ReadState();
        float[] ego = Scale("ego", -velocity.Z, velocity.X, velocity.Y, angular.Y, angular.X, -angular.Z,
            -(wheels[0].Rotation.Y + wheels[1].Rotation.Y) / 2, state.EngineRpm, state.Gear,
            body.GlobalRotation.Z, body.GlobalRotation.X, tangent.X, tangent.Y, own.Lateral,
            halfWidth + own.Lateral - field[0].HalfWidth, halfWidth - own.Lateral - field[0].HalfWidth,
            wheels.Count(wheel => wheel.IsColliding()) / 4f, Slip(0, 2, false), Slip(2, 2, false),
            Slip(0, 4, true), lastAction.X, lastAction.Y, -acceleration.Z, acceleration.X);
        history.Enqueue(ego);
        while (history.Count < DriverModel.History) history.Enqueue(ego);
        if (history.Count > DriverModel.History) history.Dequeue();
        var observation = history.Reverse().SelectMany(frame => frame).ToList();
        foreach (float look in model.Lookahead)
        {
            Vector3 local = inverse * (ToGodot(track.PointAt(own.Along + look)) - body.GlobalPosition);
            Vector2 heading = Heading(inverse * ToGodot(track.DirectionAt(own.Along + look)));
            observation.AddRange(Scale("road", local.X, local.Y, -local.Z, track.Width, heading.X, heading.Y));
        }
        foreach (int otherIndex in slots)
        {
            if (otherIndex < 0 || body.GlobalPosition.DistanceTo(cars[otherIndex].Body.GlobalPosition) > model.SensorRange)
            {
                observation.AddRange(new float[model.Groups["opponent"].Length]);
                continue;
            }
            VehicleHandle other = cars[otherIndex];
            Vector3 position = inverse * (other.Body.GlobalPosition - body.GlobalPosition);
            Vector3 relativeVelocity = inverse * (other.Body.LinearVelocity - body.LinearVelocity);
            Vector2 heading = Heading(inverse * -other.Body.GlobalBasis.Z);
            observation.AddRange(Scale("opponent", 1, 0, position.X, -position.Z, position.Y,
                relativeVelocity.X, -relativeVelocity.Z, heading.X, heading.Y, other.HalfSize.Z, other.HalfSize.X,
                track.SignedDistance(own.Along, field[otherIndex].Track.Along)));
        }
        observation.AddRange(Scale("task", cars.Count == 1 ? -1 : 1,
            (float)Math.Clamp(1 - rules.Elapsed / limit, 0, 1),
            Math.Clamp(1 - route.Travel / goal, 0, 1), route.Behind));
        if (expert != null)
        {
            var hint = expert.Hint;
            observation.AddRange(Scale("expert", baseline.X, baseline.Y, hint.Offset, hint.Rate, hint.Error,
                hint.Target, expert.TargetSpeed, 1));
        }
        return observation.ToArray();
    }

    private float[] Scale(string group, params float[] values)
    {
        var scales = model.Groups[group];
        if (scales.Length != values.Length) throw new InvalidDataException(group);
        for (int index = 0; index < values.Length; index++)
        {
            float value = values[index];
            if (!float.IsFinite(value)) throw new InvalidDataException($"Non-finite {group}[{index}]");
            var scale = scales[index];
            values[index] = scale.Name switch
            {
                null => value / scale.Number,
                "max_angle" => value / mechanicalAngle,
                "half_width" => value / halfWidth,
                "redline" => value / redline,
                "top_gear" => value / topGear,
                "tanh_error_100" => MathF.Tanh(value / 100),
                _ => throw new InvalidDataException(scale.Name)
            };
            values[index] = Math.Clamp(values[index], -model.Clip, model.Clip);
        }
        return values;
    }

    private static Vector2 Heading(Vector3 direction)
    {
        var heading = new Vector2(direction.X, -direction.Z);
        return heading.Normalized();
    }

    private float Slip(int first, int count, bool longitudinal)
    {
        float sum = 0;
        int grounded = 0;
        foreach (RayCast3D wheel in wheels.AsSpan(first, count))
        {
            if (!wheel.IsColliding()) continue;
            Vector2 slip = wheel.Get("slip_vector").AsVector2();
            sum += longitudinal ? slip.Y : -slip.X;
            grounded++;
        }
        return grounded > 0 ? sum / grounded : 0;
    }

    private sealed class RouteMemory
    {
        private double origin;
        private float highWater;
        public float Travel { get; private set; }
        public float Behind => Math.Max(0, highWater - Travel);

        public void Establish(double distance)
        {
            origin = distance;
            Travel = 0;
            highWater = 0;
        }

        public void Advance(double distance)
        {
            float travel = (float)(distance - origin);
            if (!float.IsFinite(travel)) return;
            Travel = travel;
            highWater = Math.Max(highWater, Travel);
        }
    }
}
