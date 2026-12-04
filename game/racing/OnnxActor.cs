using Godot;
using Microsoft.ML.OnnxRuntime;

namespace Racing.Game.Racing;

internal sealed class OnnxActor : IDisposable
{
    private readonly InferenceSession session;
    private readonly bool keyboard;
    private readonly int inputSize;

    public OnnxActor(byte[] model, int inputSize, bool keyboard)
    {
        this.inputSize = inputSize;
        this.keyboard = keyboard;
        using var options = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1 };
        session = new InferenceSession(model, options);
        try
        {
            if (!HasTensor(session.InputMetadata, "observation", inputSize)
                || !HasTensor(session.OutputMetadata, "action", 2))
                throw new InvalidDataException("Unexpected policy tensor shape");
            Evaluate(new float[inputSize]);
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    private static bool HasTensor(IReadOnlyDictionary<string, NodeMetadata> metadata, string name, int features) =>
        metadata.Count == 1 && metadata.TryGetValue(name, out var tensor) && tensor.IsTensor
        && tensor.ElementType == typeof(float) && tensor.Dimensions is [< 0 or 1, var width]
        && width == features;

    public Vector2 Evaluate(float[] observation)
    {
        using var input = OrtValue.CreateTensorValueFromMemory<float>(observation, [1, inputSize]);
        using var options = new RunOptions();
        using var output = session.Run(options, ["observation"], [input], ["action"]);
        var values = output.Single().GetTensorDataAsSpan<float>();
        if (values.Length != 2 || !Valid(values[0]) || !Valid(values[1]))
            throw new InvalidDataException("The policy returned invalid controls");
        return new Vector2(values[0], values[1]);
    }

    private bool Valid(float value) => float.IsFinite(value) && Math.Abs(value) <= 1
        && (!keyboard || value == MathF.Truncate(value));

    public void Dispose() => session.Dispose();
}
