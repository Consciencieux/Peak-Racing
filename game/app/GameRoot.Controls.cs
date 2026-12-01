using Godot;
using Racing.Game.Controls;

namespace Racing.Game.App;

public partial class GameRoot
{
    private sealed record BindingCapture(InputAction Action, bool Keyboard, Button Button);
    private BindingCapture? capture;
    private Label captureMessage = null!;
    private Button cancelCapture = null!;
    private readonly HashSet<(int Device, JoyAxis Axis)> heldAxes = [];

    private void ShowControls(Action back)
    {
        VBoxContainer actions = NewPage("键盘与手柄");
        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(560, 180),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true
        };
        actions.AddChild(scroll);
        var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(rows);
        var header = new HBoxContainer();
        header.AddChild(new Control { CustomMinimumSize = new Vector2(150, 0) });
        foreach (string name in new[] { "键盘", "手柄" })
        {
            var label = Text(name, 15, Muted);
            label.CustomMinimumSize = new Vector2(190, 0);
            header.AddChild(label);
        }
        rows.AddChild(header);
        foreach (InputAction action in InputBindings.Actions)
        {
            var row = new HBoxContainer();
            var label = Text(action.Label, 16, Ink);
            label.CustomMinimumSize = new Vector2(150, 36);
            row.AddChild(label);
            AddBindingButton(row, action, keyboard: true);
            AddBindingButton(row, action, keyboard: false);
            rows.AddChild(row);
        }

        captureMessage = Text("", 15, Muted);
        captureMessage.Hide();
        actions.AddChild(captureMessage);
        cancelCapture = new Button { Text = "取消改键", TooltipText = "Esc", Visible = false };
        cancelCapture.Pressed += EndCapture;
        actions.AddChild(cancelCapture);

        var deadzoneLabel = Text($"转向死区 {profile.SteeringDeadzone:P0}", 16, Ink);
        actions.AddChild(deadzoneLabel);
        var deadzone = new HSlider { MinValue = 0, MaxValue = 0.4, Step = 0.02, Value = profile.SteeringDeadzone };
        deadzone.TooltipText = "松开摇杆后仍在转向时，调高死区。";
        deadzone.ValueChanged += value =>
        {
            profile.SteeringDeadzone = (float)value;
            deadzoneLabel.Text = $"转向死区 {value:P0}";
            bindings.ApplySteeringDeadzone();
        };
        actions.AddChild(deadzone);

        var sensitivityLabel = Text($"转向灵敏度 {profile.SteeringSensitivity:0.0} 倍", 16, Ink);
        actions.AddChild(sensitivityLabel);
        var sensitivity = new HSlider { MinValue = 0.5, MaxValue = 2, Step = 0.1, Value = profile.SteeringSensitivity };
        sensitivity.ValueChanged += value =>
        {
            profile.SteeringSensitivity = (float)value;
            sensitivityLabel.Text = $"转向灵敏度 {value:0.0} 倍";
        };
        actions.AddChild(sensitivity);
        AddButton(actions, "恢复默认", () => { bindings.Reset(); store.Save(profile); ShowControls(back); });
        AddButton(actions, "完成", () => { store.Save(profile); back(); }, true);
        AddProfileStatus(actions);
    }

    private void AddBindingButton(HBoxContainer row, InputAction action, bool keyboard)
    {
        var button = new Button
        {
            Text = bindings.Display(action.Id, keyboard),
            CustomMinimumSize = new Vector2(190, 36)
        };
        button.Pressed += () => BeginCapture(action, keyboard, button);
        row.AddChild(button);
    }

    private void BeginCapture(InputAction action, bool keyboard, Button button)
    {
        EndCapture();
        capture = new BindingCapture(action, keyboard, button);
        button.Text = keyboard ? "按新键…" : action.AllowsAxis ? "按键或拨动摇杆…" : "按手柄键…";
        cancelCapture.Show();
        if (keyboard || !action.AllowsAxis) return;
        foreach (int device in Input.GetConnectedJoypads())
            for (int axis = 0; axis < (int)JoyAxis.Max; axis++)
                if (Math.Abs(Input.GetJoyAxis(device, (JoyAxis)axis)) > 0.3f)
                    heldAxes.Add((device, (JoyAxis)axis));
    }

    private void EndCapture()
    {
        if (capture is not { } active) return;
        capture = null;
        heldAxes.Clear();
        active.Button.Text = bindings.Display(active.Action.Id, active.Keyboard);
        active.Button.GrabFocus();
        captureMessage.Hide();
        cancelCapture.Hide();
    }

    public override void _Input(InputEvent input)
    {
        if (capture is not { } active || input is not (InputEventKey or InputEventJoypadButton or InputEventJoypadMotion))
            return;

        GetViewport().SetInputAsHandled();
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            EndCapture();
            return;
        }

        InputBinding? candidate = input switch
        {
            InputEventKey { Pressed: true, Echo: false } key when active.Keyboard
                => new InputBinding(BindingKind.Key, (int)key.PhysicalKeycode),
            InputEventJoypadButton { Pressed: true } button when !active.Keyboard
                => new InputBinding(BindingKind.Button, (int)button.ButtonIndex),
            InputEventJoypadMotion motion when !active.Keyboard && active.Action.AllowsAxis
                => CaptureAxis(motion),
            _ => null
        };
        if (candidate is not InputBinding binding || !binding.IsValid(active.Action.AllowsAxis)) return;

        string? conflict = bindings.Conflict(active.Action, binding);
        if (conflict != null)
        {
            captureMessage.Text = $"此键已用于「{conflict}」。";
            captureMessage.Show();
            return;
        }
        bindings.Rebind(active.Action, binding);
        EndCapture();
    }

    private InputBinding? CaptureAxis(InputEventJoypadMotion motion)
    {
        var axis = (motion.Device, motion.Axis);
        float magnitude = Math.Abs(motion.AxisValue);
        if (magnitude <= 0.3f) heldAxes.Remove(axis);
        if (magnitude < 0.75f || !heldAxes.Add(axis)) return null;
        return new InputBinding(BindingKind.Axis, (int)motion.Axis, Math.Sign(motion.AxisValue));
    }
}
