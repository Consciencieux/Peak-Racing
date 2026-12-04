using Godot;
using Racing.Game.Persistence;
using System.Text.Json.Serialization;

namespace Racing.Game.Controls;

public enum BindingKind { Key, Button, Axis }

public readonly record struct InputBinding(BindingKind Kind, int Code, int Direction = 1)
{
    [JsonIgnore] public bool IsKeyboard => Kind == BindingKind.Key;

    public bool IsValid(bool allowAxis) => Kind switch
    {
        BindingKind.Key => Code > 0 && Direction == 1,
        BindingKind.Button => Code >= 0 && Code < (int)JoyButton.Max && Direction == 1,
        BindingKind.Axis => allowAxis && Code >= 0 && Code < (int)JoyAxis.Max &&
            (Direction == 1 || Direction == -1 && (JoyAxis)Code is not (JoyAxis.TriggerLeft or JoyAxis.TriggerRight)),
        _ => false
    };

    public InputEvent ToEvent() => Kind switch
    {
        BindingKind.Key => new InputEventKey { PhysicalKeycode = (Key)Code },
        BindingKind.Button => new InputEventJoypadButton { Device = -1, ButtonIndex = (JoyButton)Code },
        BindingKind.Axis => new InputEventJoypadMotion { Device = -1, Axis = (JoyAxis)Code, AxisValue = Direction },
        _ => throw new InvalidOperationException("无法识别键位类型。")
    };
}

public readonly record struct BindingOverride(InputBinding? Keyboard, InputBinding? Gamepad);
public sealed record InputAction(string Id, string Label, InputBinding[] Defaults, bool AllowsAxis = false);

public sealed class InputBindings(PlayerProfile profile)
{
    private static InputBinding KeyBinding(Key key) => new(BindingKind.Key, (int)key);
    private static InputBinding ButtonBinding(JoyButton button) => new(BindingKind.Button, (int)button);
    private static InputBinding AxisBinding(JoyAxis axis, int direction = 1) => new(BindingKind.Axis, (int)axis, direction);

    public static IReadOnlyList<InputAction> Actions { get; } =
    [
        new("accelerate", "油门", [KeyBinding(Key.W), KeyBinding(Key.Up), AxisBinding(JoyAxis.TriggerRight)], AllowsAxis: true),
        new("brake", "刹车 / 自动倒车", [KeyBinding(Key.S), KeyBinding(Key.Down), AxisBinding(JoyAxis.TriggerLeft)], AllowsAxis: true),
        new("drive_left", "左转", [KeyBinding(Key.A), KeyBinding(Key.Left), AxisBinding(JoyAxis.LeftX, -1)], AllowsAxis: true),
        new("drive_right", "右转", [KeyBinding(Key.D), KeyBinding(Key.Right), AxisBinding(JoyAxis.LeftX)], AllowsAxis: true),
        new("handbrake", "手刹", [KeyBinding(Key.Space), ButtonBinding(JoyButton.X)], AllowsAxis: true),
        new("shift_up", "升挡", [KeyBinding(Key.E), ButtonBinding(JoyButton.RightShoulder)]),
        new("shift_down", "降挡", [KeyBinding(Key.Q), ButtonBinding(JoyButton.LeftShoulder)]),
        new("clutch", "离合", [KeyBinding(Key.Shift), ButtonBinding(JoyButton.B)], AllowsAxis: true),
        new("camera_view", "切换视角", [KeyBinding(Key.C), ButtonBinding(JoyButton.Y)]),
        new("reset_car", "重置车辆", [KeyBinding(Key.R), ButtonBinding(JoyButton.LeftStick)]),
        new("pause_game", "暂停", [KeyBinding(Key.Escape), ButtonBinding(JoyButton.Start)])
    ];

    public void Apply()
    {
        foreach (InputAction action in Actions) Apply(action);
        ApplySteeringDeadzone();
    }

    public void ApplySteeringDeadzone()
    {
        InputMap.ActionSetDeadzone("drive_left", profile.SteeringDeadzone);
        InputMap.ActionSetDeadzone("drive_right", profile.SteeringDeadzone);
    }

    private void Apply(InputAction action)
    {
        if (!InputMap.HasAction(action.Id)) InputMap.AddAction(action.Id, 0.05f);
        Input.ActionRelease(action.Id);
        InputMap.ActionEraseEvents(action.Id);
        foreach (var binding in EffectiveBindings(action, profile.ControlOverrides))
            InputMap.ActionAddEvent(action.Id, binding.ToEvent());
    }

    public string? Conflict(InputAction target, InputBinding binding)
    {
        foreach (var action in Actions)
        {
            if (action == target) continue;
            if (EffectiveBindings(action, profile.ControlOverrides).Contains(binding)) return action.Label;
        }
        return null;
    }

    public void Rebind(InputAction action, InputBinding binding)
    {
        var current = profile.ControlOverrides.GetValueOrDefault(action.Id);
        profile.ControlOverrides[action.Id] = binding.IsKeyboard
            ? current with { Keyboard = binding }
            : current with { Gamepad = binding };
        Apply(action);
    }

    public void Reset()
    {
        profile.ControlOverrides.Clear();
        profile.SteeringDeadzone = PlayerProfile.DefaultSteeringDeadzone;
        Apply();
    }

    public string Display(string id, bool keyboard)
    {
        InputAction action = Actions.First(action => action.Id == id);
        return string.Join(" / ", EffectiveBindings(action, profile.ControlOverrides)
            .Where(binding => binding.IsKeyboard == keyboard).Select(Describe));
    }

    public string Hint(string id)
    {
        string keyboard = Display(id, true), gamepad = Display(id, false);
        if (string.IsNullOrEmpty(gamepad))
            return keyboard;
        if (string.IsNullOrEmpty(keyboard))
            return $"手柄 {gamepad}";
        return $"键盘 {keyboard}，手柄 {gamepad}";
    }

    public static bool AreValidOverrides(IReadOnlyDictionary<string, BindingOverride>? overrides)
    {
        if (overrides is null || overrides.Keys.Any(id => !Actions.Any(action => action.Id == id))) return false;
        var used = new HashSet<InputBinding>();
        foreach (InputAction action in Actions)
        {
            var saved = overrides.GetValueOrDefault(action.Id);
            if (saved.Keyboard is { IsKeyboard: false } || saved.Gamepad is { IsKeyboard: true })
                return false;
            foreach (var binding in EffectiveBindings(action, overrides))
                if (!binding.IsValid(action.AllowsAxis) || !used.Add(binding)) return false;
        }
        return true;
    }

    private static IEnumerable<InputBinding> EffectiveBindings(InputAction action, IReadOnlyDictionary<string, BindingOverride> overrides)
    {
        var saved = overrides.GetValueOrDefault(action.Id);
        foreach (var binding in action.Defaults)
            if ((binding.IsKeyboard ? saved.Keyboard : saved.Gamepad) is null) yield return binding;
        if (saved.Keyboard is InputBinding keyboard) yield return keyboard;
        if (saved.Gamepad is InputBinding gamepad) yield return gamepad;
    }

    private static string Describe(InputBinding binding)
    {
        if (binding.IsKeyboard)
        {
            Key physical = (Key)binding.Code;
            Key label = DisplayServer.GetName() == "headless"
                ? physical
                : DisplayServer.KeyboardGetLabelFromPhysical(physical);
            return (label == Key.None ? physical : label) switch
            {
                Key.Escape => "Esc",
                Key.Space => "空格",
                Key.Left => "←",
                Key.Right => "→",
                Key.Up => "↑",
                Key.Down => "↓",
                var key => OS.GetKeycodeString(key)
            };
        }
        if (binding.Kind == BindingKind.Axis) return (JoyAxis)binding.Code switch
        {
            JoyAxis.LeftX => binding.Direction < 0 ? "左摇杆 ←" : "左摇杆 →",
            JoyAxis.LeftY => binding.Direction < 0 ? "左摇杆 ↑" : "左摇杆 ↓",
            JoyAxis.RightX => binding.Direction < 0 ? "右摇杆 ←" : "右摇杆 →",
            JoyAxis.RightY => binding.Direction < 0 ? "右摇杆 ↑" : "右摇杆 ↓",
            JoyAxis.TriggerLeft => "LT / L2",
            JoyAxis.TriggerRight => "RT / R2",
            _ => "未识别的手柄键"
        };
        return (JoyButton)binding.Code switch
        {
            JoyButton.A => "A / ×", JoyButton.B => "B / ○", JoyButton.X => "X / □", JoyButton.Y => "Y / △",
            JoyButton.LeftShoulder => "LB / L1", JoyButton.RightShoulder => "RB / R1",
            JoyButton.LeftStick => "左摇杆按下", JoyButton.RightStick => "右摇杆按下",
            JoyButton.Start => "菜单键", JoyButton.Back => "查看键", JoyButton.DpadUp => "方向键 ↑",
            JoyButton.DpadDown => "方向键 ↓",             JoyButton.DpadLeft => "方向键 ←", JoyButton.DpadRight => "方向键 →",
            _ => "未识别的手柄键"
        };
    }
}
