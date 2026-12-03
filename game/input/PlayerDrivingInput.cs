using Godot;
using Racing.Core.Driving;

namespace Racing.Game.Controls;

public static class PlayerDrivingInput
{
    public static float Steer(bool leftDigital, bool rightDigital, float axis)
    {
        if (leftDigital || rightDigital)
            return leftDigital && rightDigital ? 0 : rightDigital ? 1 : -1;
        return Math.Clamp(axis, -1, 1);
    }

    public static DriverCommand Read()
    {
        bool left = DigitalPressed("drive_left");
        bool right = DigitalPressed("drive_right");
        float steer = Steer(left, right, Input.GetAxis("drive_left", "drive_right"));
        int shift = (Input.IsActionJustPressed("shift_up") ? 1 : 0) - (Input.IsActionJustPressed("shift_down") ? 1 : 0);
        return new DriverCommand(steer, Input.GetActionStrength("accelerate"),
            Input.GetActionStrength("brake"), Input.GetActionStrength("handbrake"),
            Input.GetActionStrength("clutch"), shift);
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
