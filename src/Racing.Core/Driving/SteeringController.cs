namespace Racing.Core.Driving;

public readonly record struct SteeringFeedback(
    float ForwardSpeedMps,
    float LateralSpeedMps,
    float MaxWheelAngleRadians,
    bool Grounded,
    float FrontSlipRadians);

public sealed class SteeringController
{
    // GEVP process_steering uses the larger front slip angle to release steering.
    // The slip threshold and countersteer strength come from its simcade preset.
    private const float SteeringSpeed = 4.25f;
    private const float CountersteerSpeed = 11f;
    private const float SpeedDecay = 0.20f;
    private const float FrontSlipLimitRadians = 0.3f;
    private const float SteeringExponent = 1.5f;
    private const float CountersteerAssist = 0.75f;
    private float intent;

    public void Reset() => intent = 0;

    public float Update(float input, SteeringFeedback feedback, float response, double deltaSeconds)
    {
        float step = (float)deltaSeconds;
        input = Math.Clamp(input, -1, 1);
        response = Math.Clamp(response, 0.5f, 2);
        float lockAngle = feedback.MaxWheelAngleRadians;
        if (lockAngle <= 0) return 0;
        float speed = MathF.Sqrt(feedback.ForwardSpeedMps * feedback.ForwardSpeedMps
            + feedback.LateralSpeedMps * feedback.LateralSpeedMps);
        float decay = MathF.Max(speed * SpeedDecay, 0.001f);
        float rate = Math.Sign(intent) != Math.Sign(input) ? CountersteerSpeed / decay : SteeringSpeed / (decay * lockAngle);
        float change = input - intent;
        float direction = change == 0 ? input : change;
        float target = MathF.Abs(feedback.FrontSlipRadians) > FrontSlipLimitRadians
            && Math.Sign(direction) != Math.Sign(feedback.FrontSlipRadians)
            ? 0 : input;
        intent = MoveToward(intent, target, rate * response * step);

        float steer = MathF.CopySign(MathF.Pow(MathF.Abs(intent), SteeringExponent), intent);
        if (feedback.Grounded && feedback.ForwardSpeedMps > 0.5f)
        {
            float sideslip = MathF.Atan2(feedback.LateralSpeedMps, feedback.ForwardSpeedMps);
            float correction = (1 - MathF.Abs(steer)) * Math.Clamp(sideslip / lockAngle, -1, 1) * CountersteerAssist;
            if (Math.Sign(steer + correction) != Math.Sign(input))
                correction *= 1 - MathF.Abs(input);
            steer += correction;
        }
        return Math.Clamp(steer, -1, 1);
    }

    private static float MoveToward(float current, float target, float maxDelta)
    {
        float delta = target - current;
        if (Math.Abs(delta) <= maxDelta) return target;
        return current + MathF.CopySign(maxDelta, delta);
    }
}
