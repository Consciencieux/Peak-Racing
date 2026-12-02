using Godot;
using Racing.Core.Driving;
using Racing.Core.Racing;
using Racing.Core.Tracks;
using Racing.Game.Tracks;
using Racing.Game.Vehicles;

namespace Racing.Game.Racing;

public partial class RaceSession : Node3D
{
    private const string PlayerId = "Player";
    private const int CheckpointCount = 8;
    private readonly RaceOptions options;
    private readonly Action<double, int> completed;
    private readonly Action leave;
    private readonly List<VehicleHandle> cars = [];
    private LoopTrack track = null!;
    private RaceRules rules = null!;
    private TrackProjection[] projections = [];
    private bool[] resetting = [];
    private Camera3D camera = null!;
    private RaceHud hud = null!;
    private double countdown = 3;
    private int cameraMode;
    private float cameraHeading;
    private bool snapCamera = true;
    private bool resetRequested;
    private bool finished;

    public RaceSession(RaceOptions options, Action<double, int> completed, Action leave)
    {
        this.options = options;
        this.completed = completed;
        this.leave = leave;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        track = CircuitFactory.Create();
        CircuitFactory.Build(this, track);

        Color[] colors = [new("e8a42b"), new("d54e43"), new("4b8ac1"), new("e1e4e1"), new("8caa6b"), new("615778"), new("d68152"), new("b0b5b5")];
        int count = options.TimeTrial ? 1 : colors.Length;
        projections = new TrackProjection[count];
        resetting = new bool[count];

        for (int index = 0; index < count; index++)
        {
            bool player = index == 0;
            string id = player ? PlayerId : $"Driver{index}";
            float along = -4 - (index / 2) * 12f - (index % 2) * 3f;
            float lateral = options.TimeTrial ? 0 : (index % 2 == 0 ? -2 : 2);
            Vector3 forward = CircuitFactory.ToGodot(track.DirectionAt(along));
            Vector3 right = forward.Cross(Vector3.Up).Normalized();
            Vector3 position = CircuitFactory.ToGodot(track.PointAt(along)) + right * lateral + Vector3.Up * 0.6f;
            var pose = new Transform3D(Basis.LookingAt(forward, Vector3.Up), position);

            var car = VehicleFactory.Create(this, id, pose, colors[index], player);
            car.SetAssists(!player || options.Automatic, !player || options.Abs, !player || options.TractionControl);
            car.ApplyInput(new DriverCommand(0, 0, 0, 1));
            cars.Add(car);
            projections[index] = track.Project(CircuitFactory.ToNumerics(position));
        }
        rules = new RaceRules(track, cars.Select(car => car.Id), CheckpointCount, options.Laps);
        ObserveCars(establishPositions: true);
        InitializeDrivers();

        camera = new Camera3D { Current = true, Fov = 65, Far = 1000, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        AddChild(camera);
        UpdateCamera(0);
        hud = new RaceHud(options, () => SetPaused(false), ExitRace);
        AddChild(hud);
        UpdateHud();
    }

    public override void _Input(InputEvent input)
    {
        if (hud == null || finished) return;
        if (input.IsActionPressed("pause_game"))
        {
            SetPaused(!GetTree().Paused);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (GetTree().Paused) return;

        if (input.IsActionPressed("camera_view"))
        {
            cameraMode = (cameraMode + 1) % 3;
            snapCamera = true;
            GetViewport().SetInputAsHandled();
        }
        else if (countdown == 0 && input.IsActionPressed("reset_car"))
        {
            resetRequested = true;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && IsInsideTree() && hud != null && !finished)
            SetPaused(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (finished || GetTree().Paused) return;

        bool launching = countdown > 0;
        if (launching)
        {
            countdown = Math.Max(0, countdown - delta);
            if (countdown > 0) return;
        }
        else
        {
            rules.Advance(delta);
        }

        ObserveCars(establishPositions: launching);
        var player = rules.Get(PlayerId);
        if (player.Finished)
        {
            finished = true;
            hud.Hide();
            completed(player.BestLap, rules.PositionOf(PlayerId));
            return;
        }
        if (resetRequested)
        {
            resetRequested = false;
            RequestReset(0);
        }
        UpdateDriving((float)delta);
    }

    public override void _Process(double delta)
    {
        if (hud == null || GetTree().Paused || finished) return;
        UpdateCamera((float)delta);
        UpdateHud();
    }

    private void ObserveCars(bool establishPositions)
    {
        for (int index = 0; index < cars.Count; index++)
        {
            var car = cars[index];
            if (car.ResetPending) continue;
            var position = CircuitFactory.ToNumerics(car.Body.GlobalPosition);
            projections[index] = resetting[index] ? track.Project(position) : track.Project(position, projections[index].Segment);
            if (establishPositions || resetting[index])
                rules.EstablishPosition(car.Id, position, projections[index]);
            else
                rules.Observe(car.Id, position, projections[index]);
            if (index == 0 && resetting[index]) snapCamera = true;
            resetting[index] = false;
        }
    }

    private void RequestReset(int index)
    {
        if (resetting[index] || Reset(index) == null) return;
        resetting[index] = true;
        rules.InvalidateLap(cars[index].Id);
    }

    private void UpdateCamera(float delta)
    {
        var car = cars[0].Body;
        Transform3D pose = car.GetGlobalTransformInterpolated();
        float smoothing = 1 - MathF.Exp(-delta * 7);
        if (cameraMode == 0)
        {
            Vector3 back = pose.Basis.Z;
            if (back.X * back.X + back.Z * back.Z > 0.0001f)
            {
                float heading = MathF.Atan2(back.X, back.Z);
                cameraHeading = snapCamera ? heading : Mathf.LerpAngle(cameraHeading, heading, smoothing);
            }
            Vector3 forward = Vector3.Forward.Rotated(Vector3.Up, cameraHeading);
            Vector3 target = pose.Origin + Vector3.Up * 0.7f + forward * 4;
            camera.GlobalPosition = pose.Origin + Vector3.Up * 2.5f - forward * 7.5f;
            camera.LookAt(target, Vector3.Up);
        }
        else
        {
            Vector3 offset = cameraMode == 1 ? new Vector3(0, 1.0f, -1.0f) : new Vector3(0, 0.45f, -2.1f);
            camera.GlobalTransform = new Transform3D(pose.Basis.Orthonormalized(), pose * offset);
        }
        float fov = 65 + Math.Clamp(car.LinearVelocity.Length() * 0.25f, 0, 10);
        camera.Fov = snapCamera ? fov : Mathf.Lerp(camera.Fov, fov, smoothing);
        snapCamera = false;
    }

    private void UpdateHud() => hud.ShowRace(
        cars[0].ReadState(),
        rules.Get(PlayerId),
        rules.PositionOf(PlayerId),
        cars.Count,
        countdown,
        rules.Elapsed);

    private void ExitRace()
    {
        finished = true;
        GetTree().Paused = false;
        hud.Hide();
        leave();
    }

    private void SetPaused(bool paused)
    {
        GetTree().Paused = paused;
        hud.ShowPause(paused);
    }
}
