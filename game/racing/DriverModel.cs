using System.Text.Json;
using Godot;

namespace Racing.Game.Racing;

internal sealed class DriverModel : IDisposable
{
    internal readonly record struct FeatureScale(float Number, string? Name);

    private static readonly Dictionary<string, string[]> Fields = new()
    {
        ["ego"] = ["forward_speed", "right_speed", "up_speed", "yaw_rate", "pitch_rate", "roll_rate",
            "front_angle", "rpm", "gear", "roll", "pitch", "road_sin", "road_cos", "lateral", "left_margin",
            "right_margin", "grounded_fraction", "front_slip_angle", "rear_slip_angle", "drive_slip",
            "last_steer", "last_longitudinal", "forward_accel", "right_accel"],
        ["road"] = ["right", "up", "forward", "width", "heading_sin", "heading_cos"],
        ["opponent"] = ["present", "target", "right", "forward", "up", "right_velocity", "forward_velocity",
            "heading_sin", "heading_cos", "half_length", "half_width", "progress_delta"],
        ["task"] = ["kind", "time_remaining", "distance_remaining", "behind_high_water"],
        ["expert"] = ["steer", "longitudinal", "offset", "offset_speed", "brake_error", "target_offset", "target_speed", "valid"]
    };

    public Dictionary<string, FeatureScale[]> Groups { get; }
    public float[] Lookahead { get; }
    public float Clip { get; }
    public float SensorRange { get; }
    public bool Vision { get; }
    public bool Keyboard { get; }
    public bool Residual { get; }
    public Vector2 ResidualScale { get; }
    public OnnxActor Actor { get; }
    public const int Repeat = 4;
    public const int PhysicsHz = 120;
    public const int History = 3;
    public const int OpponentSlots = 7;

    public DriverModel(byte[] model, byte[] observation, byte[] network)
    {
        using var metadata = JsonDocument.Parse(model);
        using var contract = JsonDocument.Parse(observation);
        var meta = metadata.RootElement;
        var spec = contract.RootElement;
        Keyboard = meta.GetProperty("input_mode").GetString() switch
        {
            "keyboard" => true,
            "gamepad" => false,
            _ => throw new InvalidDataException("Unknown input device")
        };
        Residual = meta.GetProperty("control").GetString() switch
        {
            "residual" => true,
            "policy" => false,
            _ => throw new InvalidDataException("Unknown policy control")
        };
        string? observationType = meta.TryGetProperty("observation", out var type) ? type.GetString() : "state";
        if (observationType is not ("state" or "vision")) throw new InvalidDataException("Unknown observation type");
        Vision = observationType == "vision";
        if (Vision)
        {
            int channels = DriverView.Frames * 3;
            if (Residual || meta.GetProperty("input_dim").GetInt32() != channels * DriverView.Height * DriverView.Width
                || meta.GetProperty("decision_hz").GetSingle() != PhysicsHz / Repeat || meta.GetProperty("action_dim").GetInt32() != 2
                || spec.GetProperty("physics_hz").GetInt32() != PhysicsHz || spec.GetProperty("action_repeat").GetInt32() != Repeat
                || spec.GetProperty("width").GetInt32() != DriverView.Width || spec.GetProperty("height").GetInt32() != DriverView.Height
                || spec.GetProperty("history").GetInt32() != DriverView.Frames || spec.GetProperty("view").GetString() != "chase"
                || spec.GetProperty("layout").GetString() != "CHW" || spec.GetProperty("color").GetString() != "RGB8"
                || spec.GetProperty("history_order").GetString() != "oldest_to_current"
                || spec.GetProperty("reset_history").GetString() != "repeat_first"
                || !spec.GetProperty("action").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { "steering_right", "accelerator_minus_brake_input" }))
                throw new InvalidDataException("Incompatible camera contract");
            Groups = [];
            Lookahead = [];
            Actor = new OnnxActor(network, [channels, DriverView.Height, DriverView.Width], Keyboard);
            return;
        }
        int inputSize = Residual ? 264 : 256;
        if (meta.GetProperty("input_dim").GetInt32() != inputSize || meta.GetProperty("action_dim").GetInt32() != 2
            || meta.GetProperty("decision_hz").GetSingle() != PhysicsHz / Repeat
            || spec.GetProperty("physics_hz").GetInt32() != PhysicsHz || spec.GetProperty("action_repeat").GetInt32() != Repeat
            || spec.GetProperty("history").GetInt32() != History || spec.GetProperty("history_order").GetString() != "current_to_oldest"
            || spec.GetProperty("reset_history").GetString() != "repeat_first" || spec.GetProperty("opponent_slots").GetInt32() != OpponentSlots
            || !spec.GetProperty("action").EnumerateArray().Select(x => x.GetString())
                .SequenceEqual(new[] { "steering_right", "accelerator_minus_brake_input" }))
            throw new InvalidDataException("Incompatible player input contract");

        Lookahead = spec.GetProperty("lookahead_metres").EnumerateArray().Select(x => x.GetSingle()).ToArray();
        Clip = spec.GetProperty("clip").GetSingle();
        SensorRange = spec.GetProperty("sensor_range").GetSingle();
        if (Lookahead.Length != 16 || Lookahead.Any(distance => !float.IsFinite(distance) || distance < 0)
            || !Positive(Clip) || !Positive(SensorRange))
            throw new InvalidDataException("Invalid observation scale");

        Groups = new Dictionary<string, FeatureScale[]>();
        foreach (var (group, names) in Fields)
        {
            var entries = spec.GetProperty("groups").GetProperty(group).EnumerateArray().ToArray();
            if (!entries.Select(entry => entry[0].GetString()).SequenceEqual(names))
                throw new InvalidDataException($"Unexpected {group} observation fields");
            Groups[group] = entries.Select(entry => ReadScale(entry[1])).ToArray();
        }

        if (Residual)
        {
            float[] scale = meta.GetProperty("residual_scale").EnumerateArray().Select(value => value.GetSingle()).ToArray();
            if (scale is not [> 0 and <= 1, > 0 and <= 1] || (Keyboard && (scale[0] != 1 || scale[1] != 1)))
                throw new InvalidDataException("Invalid input residual scale");
            ResidualScale = new Vector2(scale[0], scale[1]);
        }

        Actor = new OnnxActor(network, [inputSize], Keyboard);
    }

    private static bool Positive(float number) => float.IsFinite(number) && number > 0;

    private static FeatureScale ReadScale(JsonElement scale)
    {
        if (scale.ValueKind == JsonValueKind.Number && Positive(scale.GetSingle()))
            return new FeatureScale(scale.GetSingle(), null);
        if (scale.ValueKind == JsonValueKind.String && scale.GetString() is
            "max_angle" or "half_width" or "redline" or "top_gear" or "tanh_error_100")
            return new FeatureScale(0, scale.GetString());
        throw new InvalidDataException("Unsupported observation scale");
    }

    public void Dispose() => Actor.Dispose();
}
