using Godot;
using Racing.Core.Driving;
using Racing.Core.Racing;

namespace Racing.Game.Racing;

public partial class RaceHud : CanvasLayer
{
    private readonly RaceOptions options;
    private readonly Action resumeRace;
    private readonly Action leaveRace;
    private readonly bool fixedView;
    private Label speedLabel = null!, lapLabel = null!, positionLabel = null!, timeLabel = null!, countdownLabel = null!, statusLabel = null!;
    private Label brakeAssistLabel = null!;
    private ColorRect pausePanel = null!;
    private Button resumeButton = null!;

    public RaceHud(RaceOptions options, Action resumeRace, Action leaveRace, bool fixedView = false)
    {
        this.options = options;
        this.fixedView = fixedView;
        this.resumeRace = resumeRace;
        this.leaveRace = leaveRace;
    }

    public override void _Ready()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var timing = new VBoxContainer { Position = new Vector2(40, 28), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(timing);
        lapLabel = HudLabel(22);
        positionLabel = HudLabel(20);
        timeLabel = HudLabel(18);
        statusLabel = HudLabel(18);
        timing.AddChild(lapLabel);
        timing.AddChild(positionLabel);
        timing.AddChild(timeLabel);
        timing.AddChild(statusLabel);
        brakeAssistLabel = HudLabel(18);
        timing.AddChild(brakeAssistLabel);

        speedLabel = HudLabel(30);
        speedLabel.HorizontalAlignment = HorizontalAlignment.Right;
        root.AddChild(speedLabel);
        speedLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        speedLabel.OffsetLeft = -300;
        speedLabel.OffsetTop = -115;
        speedLabel.OffsetRight = -40;
        speedLabel.OffsetBottom = -28;

        var countdownCenter = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(countdownCenter);
        countdownCenter.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        countdownLabel = HudLabel(70);
        countdownCenter.AddChild(countdownLabel);

        pausePanel = new ColorRect { Color = new Color(0.02f, 0.04f, 0.06f, 0.88f), Visible = false };
        AddChild(pausePanel);
        pausePanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var pauseCenter = new CenterContainer();
        pausePanel.AddChild(pauseCenter);
        pauseCenter.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var actions = new VBoxContainer();
        actions.AddThemeConstantOverride("separation", 12);
        pauseCenter.AddChild(actions);
        var title = HudLabel(32);
        title.Text = "暂停";
        title.HorizontalAlignment = HorizontalAlignment.Center;
        actions.AddChild(title);

        resumeButton = new Button { Text = "继续", CustomMinimumSize = new Vector2(260, 44) };
        resumeButton.Pressed += resumeRace;
        actions.AddChild(resumeButton);
        var exit = new Button { Text = "退出比赛", CustomMinimumSize = new Vector2(260, 44) };
        exit.Pressed += leaveRace;
        actions.AddChild(exit);
        var shortcuts = HudLabel(14);
        shortcuts.Text = options.Mode != RaceMode.DriverShowcase
            ? $"赛中键位\n切换视角  {options.CameraHint}\n重置车辆  {options.ResetHint}"
            : $"赛中键位\n切换视角  {options.CameraHint}";
        actions.AddChild(shortcuts);
        shortcuts.Visible = !fixedView;
    }

    public void ShowRace(VehicleState car, RacerProgress player, int place, int count, double countdown, double elapsed,
        string? alert, bool inCockpit, string? brakingNotice)
    {
        brakeAssistLabel.Visible = brakingNotice != null;
        if (brakingNotice != null) brakeAssistLabel.Text = brakingNotice;
        speedLabel.Visible = !inCockpit;
        if (speedLabel.Visible)
        {
            string gear = car.Gear < 0 ? "R" : car.Gear == 0 ? "N" : car.Gear.ToString();
            speedLabel.Text = $"{Mathf.RoundToInt(Math.Abs(car.ForwardSpeed) * 3.6f)} km/h\n{gear}   {Mathf.RoundToInt(car.EngineRpm)} rpm";
        }
        int lap = Math.Clamp(Math.Max(player.LapCount, 1), 1, options.Laps);
        lapLabel.Text = $"第 {lap}/{options.Laps} 圈";
        positionLabel.Visible = options.Mode != RaceMode.TimeTrial && !player.Finished;
        positionLabel.Text = $"名次 {place}/{count}";
        statusLabel.Visible = alert != null;
        if (alert != null) statusLabel.Text = alert;

        timeLabel.Visible = player.Started;
        if (player.Started)
        {
            double lapEnd = player.Finished ? player.FinishTime : elapsed;
            timeLabel.Text = $"本圈 {RaceTime.Format(lapEnd - player.LapStart)}";
            if (player.PenaltyTime > 0)
                timeLabel.Text += $"\n罚时 {player.PenaltyTime:0.00} 秒";
            if (double.IsFinite(player.BestLap))
                timeLabel.Text += $"\n最佳圈速 {RaceTime.Format(player.BestLap)}";
        }
        countdownLabel.Visible = countdown > 0 || elapsed < 0.75;
        countdownLabel.Text = countdown > 0 ? Math.Ceiling(countdown).ToString() : "发车";
    }

    public void ShowPause(bool paused)
    {
        pausePanel.Visible = paused;
        if (paused) resumeButton.GrabFocus();
    }

    private static Label HudLabel(int size)
    {
        var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.75f));
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        return label;
    }
}
