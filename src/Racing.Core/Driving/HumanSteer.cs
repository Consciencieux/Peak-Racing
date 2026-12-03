namespace Racing.Core.Driving;

/// <summary>Keyboard travel is normalized to the current steering range.</summary>
public sealed class HumanSteer
{
    private float steering;

    public void Reset() => steering = 0;

    public float Update(bool leftKey, bool rightKey, float axis, float delta)
    {
        if (!leftKey && !rightKey && axis != 0f)
        {
            Reset();
            return axis;
        }

        float target = (rightKey ? 1f : 0f) - (leftKey ? 1f : 0f);
        const float travelRate = 2.5f;
        if (target * steering < 0f)
        {
            // Crossing through center on opposite lock is faster than releasing the key.
            float toCenter = Math.Abs(steering) / (2 * travelRate);
            if (delta < toCenter)
            {
                steering += Math.Sign(target) * 2 * travelRate * delta;
                return steering;
            }
            delta -= toCenter;
            steering = 0f;
        }
        float step = travelRate * delta;
        steering += Math.Clamp(target - steering, -step, step);
        return steering;
    }
}
