using Godot;
using Racing.Core.Driving;

namespace Racing.Game.Controls;

public sealed class PlayerDrivingInput
{
    private readonly HumanSteer steering = new();

    public void Reset() => steering.Reset();

    public DriverCommand Read(VehicleState state, bool automatic, float delta) => Build(state, automatic, delta,
        DigitalPressed("drive_left"), DigitalPressed("drive_right"), Input.GetAxis("drive_left", "drive_right"),
        Input.GetActionStrength("accelerate"), Input.GetActionStrength("brake"), Input.GetActionStrength("handbrake"),
        (Input.IsActionJustPressed("shift_up") ? 1 : 0) - (Input.IsActionJustPressed("shift_down") ? 1 : 0),
        Input.GetActionStrength("clutch"));

    public DriverCommand FromDirections(VehicleState state, bool automatic, float delta, float steer, float longitudinal, bool keyboard) =>
        Build(state, automatic, delta, keyboard && steer < 0, keyboard && steer > 0, keyboard ? 0 : steer,
            Math.Clamp(longitudinal, 0f, 1f), Math.Clamp(-longitudinal, 0f, 1f), 0f, 0, 0f);

    private DriverCommand Build(VehicleState state, bool automatic, float delta, bool left, bool right, float steerAxis,
        float accelerate, float brake, float handbrake, int shift, float clutch)
    {
        float steer = steering.Update(left, right, steerAxis, delta);
        var (throttle, shapedBrake, direction) = MapPedals(accelerate, brake, handbrake, automatic, state.Gear);
        return new DriverCommand(steer, throttle, shapedBrake, handbrake, clutch, shift, direction);
    }

    internal static (float Throttle, float Brake, DriveDirection Direction) MapPedals(
        float throttle, float brake, float handbrake, bool automatic, int gear)
    {
        if (automatic && gear < 0) (throttle, brake) = (brake, throttle);

        float shapedThrottle = throttle * throttle;
        DriveDirection direction = DriveDirection.Unchanged;
        if (automatic && brake > 0.75f && shapedThrottle < 0.1f && handbrake < 0.1f)
            direction = gear < 0 ? DriveDirection.Forward : DriveDirection.Reverse;
        return (shapedThrottle, brake, direction);
    }

    private static bool DigitalPressed(string action)
    {
        if (!InputMap.HasAction(action)) return false;
        foreach (InputEvent ev in InputMap.ActionGetEvents(action))
        {
            switch (ev)
            {
                case InputEventKey key when Input.IsPhysicalKeyPressed(key.PhysicalKeycode):
                    return true;
                case InputEventJoypadButton button:
                    if (button.Device >= 0)
                    {
                        if (Input.IsJoyButtonPressed(button.Device, button.ButtonIndex)) return true;
                    }
                    else
                    {
                        foreach (int pad in Input.GetConnectedJoypads())
                            if (Input.IsJoyButtonPressed(pad, button.ButtonIndex)) return true;
                    }
                    break;
            }
        }
        return false;
    }
}
