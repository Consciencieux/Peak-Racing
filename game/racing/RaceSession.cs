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
    private readonly Action<double> recordLap;
    private readonly Action<double, int> completed;
    private readonly Action leave;
    private readonly List<VehicleHandle> cars = [];
    private LoopTrack track = null!;
    private RaceRules rules = null!;
    private TrackProjection[] projections = [];
    private bool playerResetPending;
    private Camera3D camera = null!;
    private ChaseCamera chaseCamera = null!;
    private RaceHud hud = null!;
    private Label3D checkpointMarker = null!;
    private double countdown = 3;
    private DrivingView cameraMode;
    private bool resetRequested;
    private bool finished;

    public RaceSession(RaceOptions options, Action<double> recordLap, Action<double, int> completed, Action leave)
    {
        this.options = options;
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
            car.SetAssists(!player || options.Automatic, !player || options.Abs, !player || options.TractionControl, !player || options.StabilityControl);
            car.ApplyInput(new DriverCommand(0, 0, 0, 1));
            cars.Add(car);
            projections[index] = track.Project(TrackCoordinates.ToNumerics(position));
        }
        rules = new RaceRules(track, cars.Select(car => car.Id), CheckpointCount, options.Laps,
            circuit.CheckpointVergeWidth);
        ObserveCars(establishPositions: true);
        InitializeDrivers();

        camera = new Camera3D { Current = true, Fov = 65, Far = 4000, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        AddChild(camera);
        chaseCamera = new ChaseCamera(camera);
        UpdateCamera(0);
        hud = new RaceHud(options, () => SetPaused(false), ExitRace);
        AddChild(hud);
        checkpointMarker = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 36,
            Modulate = new Color("ffda90"),
            Visible = false
        };
        AddChild(checkpointMarker);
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
            cameraMode = cameraMode == DrivingView.Bumper ? DrivingView.Chase : cameraMode + 1;
            chaseCamera.SnapNext();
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
        if (what != NotificationApplicationFocusOut) return;
        ResetPlayerControl();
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
            if (countdown > 0) return;
        }
        else
        {
            rules.Advance(delta);
        }

        var player = rules.Get(PlayerId);
        double previousBest = player.BestLap;
        ObserveCars(establishPositions: launching);
        if (player.BestLap < previousBest) recordLap(player.BestLap);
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
            ResetPlayer();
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
            bool resetApplied = index == 0 && playerResetPending;
            if (resetApplied && car.ResetPending) continue;
            var position = TrackCoordinates.ToNumerics(car.Body.GlobalPosition);
            projections[index] = resetApplied ? track.Project(position) : track.Project(position, projections[index].Segment);
            if (establishPositions || resetApplied)
                rules.EstablishPosition(car.Id, position, projections[index]);
            else
                rules.Observe(car.Id, position, projections[index], car.OutsideTrackLimits);
            if (resetApplied)
            {
                chaseCamera.SnapNext();
                playerResetPending = false;
            }
        }
    }

    private void UpdateCamera(float delta) => chaseCamera.Update(cars[0], cameraMode, delta);

    private void UpdateHud()
    {
        var player = rules.Get(PlayerId);
        string? missed = player.MissedCheckpoint ? CheckpointName(player) : null;
        checkpointMarker.Visible = missed != null;
        if (missed != null)
        {
            checkpointMarker.Text = missed;
            checkpointMarker.Position = TrackCoordinates.ToGodot(track.PointAt(rules.CheckpointDistance(player.NextCheckpoint)))
                + Vector3.Up * 3;
        }
        hud.ShowRace(cars[0].ReadState(), player, rules.PositionOf(PlayerId), cars.Count, countdown, rules.Elapsed, missed,
            cameraMode == DrivingView.Cockpit);
    }

    private static string CheckpointName(RacerProgress player) => player.NextCheckpoint == 0
        ? player.Started ? "终点线" : "起跑线"
        : $"第 {player.NextCheckpoint} 个检查点";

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
