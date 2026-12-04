using Godot;
using Racing.Core.Driving;
using Racing.Core.Racing;
using Racing.Core.Tracks;
using Racing.Game.Tracks;
using Racing.Game.Persistence;
using Racing.Game.Vehicles;

namespace Racing.Game.Racing;

public partial class RaceSession : Node3D
{
    private const string PlayerId = "Player";
    private readonly RaceOptions options;
    private readonly DriverModel? model;
    private readonly Action modelFailed;
    private readonly Action<double> recordLap;
    private readonly Action<double, int, double> completed;
    private readonly Action leave;
    private readonly List<VehicleHandle> cars = [];
    private LoopTrack track = null!;
    private RaceRules rules = null!;
    private TrackProjection[] projections = [];
    private bool playerResetPending;
    private bool policyStarted;
    private PolicyDriver? policy;
    private Camera3D camera = null!;
    private ChaseCamera chaseCamera = null!;
    private RaceHud hud = null!;
    private const double WrongWaySeconds = 1;
    private double countdown = 3;
    private double resetAlertLeft;
    private double wrongWaySeconds;
    private DrivingView cameraMode;
    private bool resetRequested;
    private bool finished;

    internal RaceSession(RaceOptions options, Action<double> recordLap, Action<double, int, double> completed,
        Action leave, DriverModel? model, Action modelFailed)
    {
        this.options = options;
        this.model = model;
        this.modelFailed = modelFailed;
        this.recordLap = recordLap;
        this.completed = completed;
        this.leave = leave;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        var circuit = GD.Load<PackedScene>(options.Circuit.ScenePath).Instantiate<RaceCircuit>();
        AddChild(circuit);
        track = circuit.Track;

        Color[] colors = [new("e8a42b"), new("d54e43"), new("4b8ac1"), new("e1e4e1"), new("8caa6b"), new("615778"), new("d68152"), new("b0b5b5")];
        bool timeTrial = options.Mode == RaceMode.TimeTrial;
        int count = timeTrial ? 1 : colors.Length;
        projections = new TrackProjection[count];

        for (int index = 0; index < count; index++)
        {
            bool player = index == 0;
            string id = player ? PlayerId : $"Driver{index}";
            float along = -4 - (index / 2) * 12f - (index % 2) * 3f;
            float lateral = timeTrial ? 0 : (index % 2 == 0 ? -2 : 2);
            Vector3 forward = TrackCoordinates.ToGodot(track.DirectionAt(along));
            Vector3 right = forward.Cross(Vector3.Up).Normalized();
            Vector3 position = TrackCoordinates.ToGodot(track.PointAt(along)) + right * lateral + Vector3.Up * 0.6f;
            var pose = new Transform3D(Basis.LookingAt(forward, Vector3.Up), position);

            var car = VehicleFactory.Create(this, id, pose, colors[index], player);
            car.SteeringAssist = options.SteeringAssist;
            car.SetAssists(options.Automatic, options.Abs, options.TractionControl, options.StabilityControl);
            car.ApplyInput(new DriverCommand(0, 0, 0, 1));
            cars.Add(car);
            projections[index] = track.Project(TrackCoordinates.ToNumerics(position));
        }
        rules = new RaceRules(track, cars.Select(car => car.Id), options.Laps,
            options.Mode != RaceMode.TimeTrial);
        ObserveCars(0, establishPositions: true);
        InitializeDrivers();

        camera = new Camera3D { Current = true, Fov = 65, Far = 4000, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        AddChild(camera);
        chaseCamera = new ChaseCamera(camera);
        UpdateCamera(0);
        hud = new RaceHud(options, () => SetPaused(false), ExitRace, model?.Vision == true);
        AddChild(hud);
        UpdateHud(0);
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

        if (model?.Vision != true && input.IsActionPressed("camera_view"))
        {
            cameraMode = cameraMode == DrivingView.Bumper ? DrivingView.Chase : cameraMode + 1;
            chaseCamera.SnapNext();
            GetViewport().SetInputAsHandled();
        }
        else if (model == null && countdown == 0 && input.IsActionPressed("reset_car"))
        {
            resetRequested = true;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what != NotificationApplicationFocusOut) return;
        if (IsInsideTree() && hud != null && !finished)
            SetPaused(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (finished || GetTree().Paused) return;

        bool launching = countdown > 0;
        if (launching)
        {
            countdown = Math.Max(0, countdown - delta);
            if (countdown > 0)
            {
                SampleCamera((float)delta);
                return;
            }
        }
        else
        {
            rules.Advance(delta);
        }

        var player = rules.Get(PlayerId);
        double previousBest = player.BestLap;
        ObserveCars((float)delta, establishPositions: launching);
        if (player.BestLap < previousBest) recordLap(player.BestLap);
        if (rules.CanFinalize(PlayerId))
        {
            finished = true;
            hud.Hide();
            completed(player.BestLap, rules.PositionOf(PlayerId), player.PenaltyTime);
            return;
        }
        if (resetRequested)
        {
            resetRequested = false;
            if (policy == null && !player.Finished) ResetPlayer();
        }
        try { UpdateDriving((float)delta); }
        catch (Exception error) when (model != null && DriverModels.IsPackageError(error))
        {
            GD.PushWarning($"模型车手无法继续比赛（{error.Message}）");
            finished = true;
            Callable.From(modelFailed).CallDeferred();
            return;
        }
        SampleCamera((float)delta);
    }

    private void SampleCamera(float delta)
    {
        if (cars.Count > 0)
            chaseCamera.SampleMotion(cars[0].Body, delta);
    }

    public override void _Process(double delta)
    {
        if (hud == null || finished) return;
        if (!GetTree().Paused && resetAlertLeft > 0) resetAlertLeft = Math.Max(0, resetAlertLeft - delta);
        if (GetTree().Paused) return;
        UpdateCamera((float)delta);
        UpdateHud((float)delta);
    }

    private void ObserveCars(float delta, bool establishPositions)
    {
        for (int index = 0; index < cars.Count; index++)
        {
            var car = cars[index];
            bool resetApplied = index == 0 && playerResetPending;
            if (resetApplied && car.ResetPending) continue;
            var position = TrackCoordinates.ToNumerics(car.Body.GlobalPosition);
            projections[index] = resetApplied ? track.Project(position) : track.Project(position, projections[index].Segment);
            if (resetApplied)
                rules.Relocate(car.Id, position, projections[index]);
            else if (establishPositions)
                rules.EstablishPosition(car.Id, position, projections[index]);
            else
            {
                SurfaceContact contact = car.ReadContact();
                if (contact == SurfaceContact.Air &&
                    Math.Abs(projections[index].Lateral) > track.Width * 0.5f + 2f)
                    contact = SurfaceContact.Off;
                rules.Observe(car.Id, position, projections[index], delta, contact, car.TouchesWall(),
                    car.HalfSize.X * 2f, car.Body.LinearVelocity.Length());
            }
            if (resetApplied)
            {
                chaseCamera.ResetMotion();
                playerResetPending = false;
            }
        }
    }

    private void UpdateCamera(float delta) => chaseCamera.Update(cars[0], cameraMode, delta);

    private void UpdateHud(float delta)
    {
        var player = rules.Get(PlayerId);
        var car = cars[0];
        Vector3 forward = -car.Body.GlobalBasis.Z;
        Vector3 trackForward = TrackCoordinates.ToGodot(track.DirectionAt(projections[0].Along));
        bool pointingBack = player.Started && forward.Dot(trackForward) < 0f;
        wrongWaySeconds = pointingBack ? wrongWaySeconds + delta : 0;
        string? alert = resetAlertLeft > 0 ? "附近有车，稍后再试" : player.Notice;
        if (wrongWaySeconds >= WrongWaySeconds) alert = alert == null ? "逆行" : alert + "\n逆行";
        if (policy != null) alert = alert == null ? "模型车手" : "模型车手\n" + alert;
        if (player.Finished) alert = "正在结算";
        hud.ShowRace(car.ReadState(), player, rules.PositionOf(PlayerId), cars.Count, countdown, rules.Elapsed, alert,
            cameraMode == DrivingView.Cockpit, brakingNotice);
    }

    public override void _ExitTree() => model?.Dispose();

    private void ExitRace()
    {
        finished = true;
        GetTree().Paused = false;
        hud.Hide();
        leave();
    }

    private void SetPaused(bool paused)
    {
        if (paused && model == null) playerInput.Reset();
        GetTree().Paused = paused;
        hud.ShowPause(paused);
    }
}
