using Godot;
using Racing.Game.Persistence;
using Racing.Game.Racing;
using Racing.Game.Controls;

namespace Racing.Game.App;

public partial class GameRoot : Node
{
    private readonly ProfileStore store = new();
    private PlayerProfile profile = null!;
    private CanvasLayer menuLayer = null!;
    private Control? page;
    private RaceSession? session;
    private InputBindings bindings = null!;
    private static readonly Color Ink = new("e8ece8"), Muted = new("9caeb1"), Accent = new("e5a637");

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        profile = store.Load();
        bindings = new InputBindings(profile);
        bindings.Apply();
        ApplyDisplay();
        ApplyVolume();
        menuLayer = new CanvasLayer();
        AddChild(menuLayer);
        ShowMainMenu();
    }

    private VBoxContainer NewPage(string heading)
    {
        capture = null;
        if (page != null)
        {
            page.Hide();
            page.QueueFree();
        }
        var bg = new ColorRect { Color = new Color("101d25") };
        bg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        menuLayer.AddChild(bg);
        page = bg;
        var stripe = new ColorRect { Color = Accent, Position = new Vector2(68, 62), Size = new Vector2(48, 5), MouseFilter = Control.MouseFilterEnum.Ignore };
        bg.AddChild(stripe);
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 68);
        margin.AddThemeConstantOverride("margin_top", 88);
        margin.AddThemeConstantOverride("margin_right", 68);
        margin.AddThemeConstantOverride("margin_bottom", 54);
        bg.AddChild(margin);
        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 8);
        margin.AddChild(outer);
        outer.AddChild(Text(heading, 48, Ink));
        var columns = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 100);
        outer.AddChild(columns);
        var actions = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0) };
        actions.AddThemeConstantOverride("separation", 10);
        columns.AddChild(actions);
        return actions;
    }

    private void ShowMainMenu()
    {
        menuLayer.Visible = true;
        VBoxContainer actions = NewPage("Peak Racing");
        AddButton(actions, "快速比赛", () => ShowEvent(false), true);
        AddButton(actions, "计时赛", () => ShowEvent(true));
        AddButton(actions, "设置", () => ShowSettings(ShowMainMenu));
        AddButton(actions, "退出", () => GetTree().Quit());
        AddProfileStatus(actions, showBackup: true);
        if (store.NeedsRecovery) AddButton(actions, "重建存档…", ConfirmRecovery);
    }

    private void ShowEvent(bool timeTrial)
    {
        VBoxContainer actions = NewPage(timeTrial ? "计时赛" : "快速比赛");
        actions.AddChild(Text($"{RaceOptions.DefaultLaps} 圈", 19, Ink));
        if (profile.BestLap(timeTrial) is double best)
            actions.AddChild(Text($"最佳圈速 {RaceTime.Format(best)}", 17, Ink));
        AddButton(actions, "开始比赛", () => StartRace(timeTrial), true);
        AddButton(actions, "设置", () => ShowSettings(() => ShowEvent(timeTrial)));
        AddButton(actions, "返回", ShowMainMenu);
        AddProfileStatus(actions);
    }

    private void ShowSettings(Action back)
    {
        VBoxContainer actions = NewPage("设置");
        AddToggle(actions, "自动换挡", profile.Automatic, value => profile.Automatic = value);
        AddToggle(actions, "防抱死（ABS）", profile.Abs, value => profile.Abs = value);
        AddToggle(actions, "牵引力控制（TCS）", profile.TractionControl, value => profile.TractionControl = value);
        AddToggle(actions, "稳定辅助", profile.StabilityControl, value => profile.StabilityControl = value);
        AddToggle(actions, "全屏", profile.Fullscreen, value => { profile.Fullscreen = value; ApplyDisplay(); });
        actions.AddChild(Text("音量", 17, Muted));
        var slider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = profile.Volume, CustomMinimumSize = new Vector2(340, 30) };
        slider.ValueChanged += value => { profile.Volume = (float)value; ApplyVolume(); };
        actions.AddChild(slider);
        AddButton(actions, "键盘与手柄", () => ShowControls(() => ShowSettings(back)));
        AddButton(actions, "完成", () => { store.Save(profile); back(); }, true);
        AddProfileStatus(actions);
    }

    private void ConfirmRecovery()
    {
        var dialog = new ConfirmationDialog
        {
            Title = "重建存档",
            DialogText = "覆盖损坏的存档，保存当前设置和成绩？",
            DialogAutowrap = true,
            OkButtonText = "重建",
            CancelButtonText = "取消"
        };
        dialog.Confirmed += () =>
        {
            store.Recover(profile);
            dialog.QueueFree();
            ShowMainMenu();
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered(new Vector2I(460, 150));
        dialog.GetCancelButton().GrabFocus();
    }

    private void AddProfileStatus(VBoxContainer actions, bool showBackup = false)
    {
        string? status = store.SaveFailed ? "保存失败。请检查磁盘空间和写入权限。" :
            store.StorageUnavailable && store.RecoveredBackup ? "已载入备份，无法保存。" :
            store.StorageUnavailable ? "无法读取存档。请检查文件权限。" :
            store.NeedsRecovery ? "存档损坏，无法保存。" :
            showBackup && store.RecoveredBackup ? "已载入备份存档。" : null;
        if (status != null) actions.AddChild(Text(status, 16, Accent));
    }

    private void StartRace(bool timeTrial)
    {
        if (session != null) return;
        var options = new RaceOptions
        {
            TimeTrial = timeTrial,
            Automatic = profile.Automatic,
            Abs = profile.Abs,
            TractionControl = profile.TractionControl,
            StabilityControl = profile.StabilityControl,
            SteeringResponse = profile.SteeringResponse,
            CameraHint = bindings.Hint("camera_view"),
            ResetHint = bindings.Hint("reset_car")
        };
        menuLayer.Visible = false;
        session = new RaceSession(options, bestLap => RecordLap(timeTrial, bestLap),
            (bestLap, position) => FinishRace(timeTrial, bestLap, position), LeaveRace);
        AddChild(session);
    }

    private void RecordLap(bool timeTrial, double bestLap)
    {
        if (profile.RecordLap(timeTrial, bestLap) || store.SaveFailed || store.RecoveredBackup)
            store.Save(profile);
    }

    private void FinishRace(bool timeTrial, double bestLap, int position)
    {
        RaceSession? completed = session;
        Callable.From(() =>
        {
            if (completed == null || session != completed) return;
            RemoveRace();
            ShowResults(timeTrial, bestLap, position);
        }).CallDeferred();
    }

    private void ShowResults(bool timeTrial, double bestLap, int position)
    {
        menuLayer.Visible = true;
        VBoxContainer actions = NewPage(timeTrial ? "成绩" : $"第 {position} 名");
        actions.AddChild(Text(double.IsFinite(bestLap) ? $"最佳圈速 {RaceTime.Format(bestLap)}" : "无有效圈速", 19, Ink));
        AddButton(actions, "重赛", () => StartRace(timeTrial), true);
        AddButton(actions, "主菜单", ShowMainMenu);
        AddProfileStatus(actions);
    }

    private void LeaveRace()
    {
        RemoveRace();
        ShowMainMenu();
    }

    private void RemoveRace()
    {
        if (session == null) return;
        session.ProcessMode = ProcessModeEnum.Disabled;
        session.QueueFree();
        session = null;
        GetTree().Paused = false;
    }

    private void ApplyDisplay() => DisplayServer.WindowSetMode(
        profile.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);

    private void ApplyVolume() => AudioServer.SetBusVolumeLinear(0, profile.Volume);

    private static Label Text(string text, int size, Color color)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static void AddButton(VBoxContainer parent, string text, Action action, bool primary = false)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(360, 52), Alignment = HorizontalAlignment.Left };
        var normal = new StyleBoxFlat { BgColor = primary ? Accent : new Color("263943"), ContentMarginLeft = 18, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = primary ? new Color("f3bc58") : new Color("36515e");
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        var focus = new StyleBoxFlat { BorderColor = Ink, DrawCenter = false };
        focus.SetBorderWidthAll(2);
        button.AddThemeStyleboxOverride("focus", focus);
        button.AddThemeFontSizeOverride("font_size", 18);
        button.AddThemeColorOverride("font_color", primary ? new Color("172129") : Ink);
        button.AddThemeColorOverride("font_hover_color", primary ? new Color("172129") : Ink);
        button.Pressed += action;
        parent.AddChild(button);
        if (primary) button.CallDeferred(Control.MethodName.GrabFocus);
    }

    private static void AddToggle(VBoxContainer parent, string text, bool initial, Action<bool> changed)
    {
        var toggle = new CheckButton { Text = text, ButtonPressed = initial, CustomMinimumSize = new Vector2(350, 38) };
        toggle.AddThemeFontSizeOverride("font_size", 17);
        toggle.Toggled += value => changed(value);
        parent.AddChild(toggle);
    }

}
