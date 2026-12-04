using Godot;
using Racing.Game.Persistence;
using Racing.Game.Racing;
using Racing.Game.Controls;
using Racing.Game.Tracks;

namespace Racing.Game.App;

public partial class GameRoot : Node
{
    private readonly ProfileStore store = new();
    private PlayerProfile profile = null!;
    private CanvasLayer menuLayer = null!;
    private Control? page;
    private RaceSession? session;
    private InputBindings bindings = null!;
    private int selectedCircuit;
    private RaceMode selectedMode;
    private int selectedLaps = 1;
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
        AddButton(actions, "比赛", ShowEvent, true);
        AddButton(actions, "设置", () => ShowSettings(ShowMainMenu));
        AddButton(actions, "退出", () => GetTree().Quit());
        AddProfileStatus(actions, showBackup: true);
        if (store.NeedsRecovery) AddButton(actions, "清除存档…", ConfirmRecovery);
    }

    private void ShowEvent() => ShowEvent(null);

    private void ShowEvent(string? notice)
    {
        menuLayer.Visible = true;
        VBoxContainer actions = NewPage("比赛");
        var circuits = new OptionButton();
        foreach (var circuit in CircuitDefinition.All)
            circuits.AddItem(circuit.Name);
        circuits.Select(selectedCircuit);
        AddEventField(actions, "赛道", circuits);

        var modes = new OptionButton();
        modes.AddItem("快速比赛", (int)RaceMode.QuickRace);
        modes.AddItem("计时赛", (int)RaceMode.TimeTrial);
        modes.AddItem("AI 车手展示", (int)RaceMode.DriverShowcase);
        modes.Select(modes.GetItemIndex((int)selectedMode));
        AddEventField(actions, "赛制", modes);

        var laps = new SpinBox
        {
            MinValue = 1, MaxValue = 99, Step = 1, Value = selectedLaps, SelectAllOnFocus = true
        };
        AddEventField(actions, "圈数", laps);
        var lapInput = laps.GetLineEdit();
        lapInput.AccessibilityName = "圈数";
        lapInput.GuiInput += input =>
        {
            if (input is not (InputEventJoypadButton or InputEventJoypadMotion)) return;
            if (input.IsActionPressed("ui_left")) laps.Value--;
            else if (input.IsActionPressed("ui_right")) laps.Value++;
            else return;
            lapInput.AcceptEvent();
        };
        laps.ValueChanged += value => selectedLaps = (int)value;

        var record = Text("", 17, Ink);
        actions.AddChild(record);
        void RefreshRecord()
        {
            double? best = profile.BestLap(CircuitDefinition.All[selectedCircuit].Id, selectedMode);
            record.Visible = best.HasValue;
            if (best.HasValue) record.Text = $"最佳圈速 {RaceTime.Format(best.Value)}";
        }

        var modelStatus = Text(notice ?? DriverModels.Status(profile), 17, Muted);
        Button import = AddButton(actions, "导入模型", () => ChooseDriverModel(modelStatus));
        actions.AddChild(modelStatus);
        void ShowModelControls()
        {
            bool showcase = selectedMode == RaceMode.DriverShowcase;
            import.Visible = showcase;
            modelStatus.Visible = showcase;
        }

        circuits.ItemSelected += index => { selectedCircuit = (int)index; RefreshRecord(); };
        modes.ItemSelected += index =>
        {
            selectedMode = (RaceMode)modes.GetItemId((int)index);
            RefreshRecord();
            ShowModelControls();
        };
        RefreshRecord();
        ShowModelControls();
        AddButton(actions, "开始比赛", () =>
        {
            laps.Apply();
            bool showcase = selectedMode == RaceMode.DriverShowcase;
            StartRace(new RaceOptions(CircuitDefinition.All[selectedCircuit], selectedMode, selectedLaps)
            {
                SteeringAssist = showcase || profile.SteeringAssist,
                CornerBraking = !showcase && profile.CornerBraking,
                BrakingIndicator = !showcase && profile.BrakingIndicator,
                Automatic = showcase || profile.Automatic,
                Abs = showcase || profile.Abs,
                TractionControl = showcase || profile.TractionControl,
                StabilityControl = showcase || profile.StabilityControl,
                CameraHint = bindings.Hint("camera_view"),
                ResetHint = bindings.Hint("reset_car")
            }, modelStatus);
        }, true);
        AddButton(actions, "驾驶设置", () => { laps.Apply(); ShowDrivingAssists(ShowEvent); });
        AddButton(actions, "返回", ShowMainMenu);
        AddProfileStatus(actions);
    }

    private static void AddEventField(VBoxContainer actions, string title, Control field)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        actions.AddChild(row);
        var label = Text(title, 17, Ink);
        label.CustomMinimumSize = new Vector2(76, 0);
        label.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(label);
        field.AccessibilityName = title;
        field.CustomMinimumSize = new Vector2(0, 44);
        field.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        field.AddThemeFontSizeOverride("font_size", 18);
        row.AddChild(field);
    }

    private void ShowSettings(Action back)
    {
        VBoxContainer actions = NewPage("设置");
        AddButton(actions, "驾驶辅助", () => ShowDrivingAssists(() => ShowSettings(back)));
        AddToggle(actions, "全屏", profile.Fullscreen, value => { profile.Fullscreen = value; ApplyDisplay(); });
        actions.AddChild(Text("音量", 17, Muted));
        var slider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = profile.Volume, CustomMinimumSize = new Vector2(340, 30) };
        slider.ValueChanged += value => { profile.Volume = (float)value; ApplyVolume(); };
        actions.AddChild(slider);
        AddButton(actions, "键盘与手柄", () => ShowControls(() => ShowSettings(back)));
        AddButton(actions, "完成", () => { store.Save(profile); back(); }, true);
        AddProfileStatus(actions);
    }

    private void ShowDrivingAssists(Action back)
    {
        var actions = NewPage("驾驶辅助");
        var preset = new OptionButton();
        preset.AddItem("标准");
        preset.AddItem("手动刹车");
        preset.AddItem("自定义");
        preset.SetItemDisabled(2, true);
        void RefreshPreset()
        {
            bool defaults = profile.Automatic && profile.Abs && profile.TractionControl &&
                profile.StabilityControl && profile.SteeringAssist && profile.BrakingIndicator;
            preset.Select(defaults ? (profile.CornerBraking ? 0 : 1) : 2);
        }
        AddEventField(actions, "预设", preset);
        void Toggle(string label, bool initial, Action<bool> set) =>
            AddToggle(actions, label, initial, value => { set(value); RefreshPreset(); });
        Toggle("自动换挡", profile.Automatic, v => profile.Automatic = v);
        Toggle("防抱死（ABS）", profile.Abs, v => profile.Abs = v);
        Toggle("牵引力控制（TCS）", profile.TractionControl, v => profile.TractionControl = v);
        Toggle("稳定辅助", profile.StabilityControl, v => profile.StabilityControl = v);
        Toggle("转向辅助", profile.SteeringAssist, v => profile.SteeringAssist = v);
        Toggle("弯前自动刹车", profile.CornerBraking, v => profile.CornerBraking = v);
        Toggle("刹车提示", profile.BrakingIndicator, v => profile.BrakingIndicator = v);
        RefreshPreset();
        preset.ItemSelected += index =>
        {
            profile.Automatic = profile.Abs = profile.TractionControl = profile.StabilityControl = profile.SteeringAssist = true;
            profile.CornerBraking = index == 0;
            profile.BrakingIndicator = true;
            ShowDrivingAssists(back);
        };
        AddButton(actions, "完成", () => { store.Save(profile); back(); }, true);
    }

    private void ConfirmRecovery()
    {
        var dialog = new ConfirmationDialog
        {
            Title = "清除存档",
            DialogText = "存档无法读取。清除后，已有的设置和成绩会丢失。",
            DialogAutowrap = true,
            OkButtonText = "清除存档",
            CancelButtonText = "取消"
        };
        dialog.Confirmed += () =>
        {
            if (store.TryClear(out PlayerProfile fresh))
            {
                profile = fresh;
                bindings = new InputBindings(profile);
                bindings.Apply();
                ApplyDisplay();
                ApplyVolume();
            }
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
        string? status = store.NeedsRecovery ? (store.SaveFailed ? "未能清除存档，请重试。" : "存档无法读取。") :
            store.SaveFailed ? "设置和成绩这次没有保存。" :
            store.StorageUnavailable && !store.RecoveredBackup ? "存档无法读取。" :
            showBackup && store.RecoveredBackup ? "已恢复上次的设置和成绩。" : null;
        if (status != null) actions.AddChild(Text(status, 16, Accent));
    }

    private void ChooseDriverModel(Label status)
    {
        var dialog = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenDir,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = "导入模型"
        };
        dialog.DirSelected += path =>
        {
            if (DriverModels.TryImport(profile, path, out string imported))
            {
                store.Save(profile);
                status.Text = store.SaveFailed ? "模型已导入，设置这次没有保存。" : imported;
            }
            else status.Text = imported;
            dialog.QueueFree();
        };
        dialog.Canceled += () => dialog.QueueFree();
        AddChild(dialog);
        dialog.PopupCentered(new Vector2I(960, 640));
    }

    private void StartRace(RaceOptions options, Label? modelStatus = null)
    {
        if (session != null) return;
        DriverModel? model = null;
        if (options.Mode == RaceMode.DriverShowcase)
        {
            try { model = DriverModels.Load(DriverModels.PackagePath); }
            catch (Exception error) when (DriverModels.IsPackageError(error))
            {
                GD.PushWarning($"无法启动模型车手（{error.Message}）");
                const string message = "请导入可用的车手模型。";
                if (modelStatus != null) modelStatus.Text = message;
                else ShowEvent(message);
                return;
            }
        }
        menuLayer.Visible = false;
        session = new RaceSession(options, bestLap => RecordLap(options, bestLap),
            (bestLap, position, penalty) => FinishRace(options, bestLap, position, penalty), LeaveRace, model, () =>
            {
                RemoveRace();
                ShowEvent("模型车手无法继续比赛，请重新导入模型。");
            });
        AddChild(session);
    }

    private void RecordLap(RaceOptions options, double bestLap)
    {
        if (options.Mode == RaceMode.DriverShowcase) return;
        if (profile.RecordLap(options.Circuit.Id, options.Mode, bestLap) || store.SaveFailed || store.RecoveredBackup)
            store.Save(profile);
    }

    private void FinishRace(RaceOptions options, double bestLap, int position, double penalty)
    {
        RaceSession? completed = session;
        Callable.From(() =>
        {
            if (completed == null || session != completed) return;
            RemoveRace();
            ShowResults(options, bestLap, position, penalty);
        }).CallDeferred();
    }

    private void ShowResults(RaceOptions options, double bestLap, int position, double penalty)
    {
        menuLayer.Visible = true;
        VBoxContainer actions = NewPage(options.Mode == RaceMode.TimeTrial ? "成绩" : $"第 {position} 名");
        actions.AddChild(Text(double.IsFinite(bestLap) ? $"最佳圈速 {RaceTime.Format(bestLap)}" : "无有效圈速", 19, Ink));
        if (penalty > 0) actions.AddChild(Text($"罚时 {penalty:0.00} 秒", 19, Ink));
        AddButton(actions, "重赛", () => StartRace(options), true);
        AddButton(actions, "比赛设置", ShowEvent);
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

    private static Button AddButton(VBoxContainer parent, string text, Action action, bool primary = false)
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
        return button;
    }

    private static void AddToggle(VBoxContainer parent, string text, bool initial, Action<bool> changed)
    {
        var toggle = new CheckButton { Text = text, ButtonPressed = initial, CustomMinimumSize = new Vector2(350, 38) };
        toggle.AddThemeFontSizeOverride("font_size", 17);
        toggle.Toggled += value => changed(value);
        parent.AddChild(toggle);
    }

}
