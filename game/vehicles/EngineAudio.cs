using System.Buffers.Binary;
using Godot;

namespace Racing.Game.Vehicles;

public partial class EngineAudio : AudioStreamPlayer3D
{
    private const int SampleRate = 32_000;
    private const int BlockSize = 256;
    private const int CyclesPerLoop = 16;
    private static readonly int[] RecordedRpm = [700, 1500, 2750, 4250, 6500];
    private static readonly Lazy<short[][]> Recordings = new(LoadRecordings);

    private readonly Vector2[] block = new Vector2[BlockSize];
    private RigidBody3D vehicle = null!;
    private AudioStreamGeneratorPlayback? playback;
    private int bufferCapacity;
    private float rpm;
    private float load;
    private double cycle = Random.Shared.NextDouble() * CyclesPerLoop;

    public override void _Ready()
    {
        vehicle = GetParent<RigidBody3D>();
        rpm = vehicle.Get("idle_rpm").AsSingle();
        _ = Recordings.Value;
        Stream = new AudioStreamGenerator { MixRate = SampleRate, BufferLength = 0.2f };
        Play();
        playback = (AudioStreamGeneratorPlayback)GetStreamPlayback();
        bufferCapacity = playback.GetFramesAvailable();
        FillBuffer(rpm, 0f);
    }

    public override void _Process(double delta)
    {
        float targetRpm = Math.Max(RecordedRpm[0], vehicle.Get("motor_rpm").AsSingle());
        float targetLoad = Math.Clamp(vehicle.Get("throttle_amount").AsSingle(), 0f, 1f);
        FillBuffer(targetRpm, targetLoad);
    }

    public override void _ExitTree()
    {
        Stop();
        playback?.Dispose();
        playback = null;
    }

    private void FillBuffer(float targetRpm, float targetLoad)
    {
        if (playback == null) return;
        // Leave room for the driver's mix interval without adding the full ring buffer as latency.
        double mixInterval = AudioServer.GetTimeSinceLastMix() + AudioServer.GetTimeToNextMix();
        int targetFrames = Math.Min(bufferCapacity, (int)Math.Ceiling((mixInterval + 0.04) * SampleRate));
        int available = playback.GetFramesAvailable();
        int blocks = (available - (bufferCapacity - targetFrames)) / BlockSize;
        int frames = blocks * BlockSize;
        if (frames <= 0) return;
        // Interpolate queued controls to keep gear changes and pedal transitions continuous.
        float rpmStep = (targetRpm - rpm) / frames;
        float loadStep = (targetLoad - load) / frames;
        short[][] samples = Recordings.Value;
        for (int i = 0; i < blocks; i++)
        {
            for (int frame = 0; frame < block.Length; frame++)
            {
                rpm += rpmStep;
                load += loadStep;
                cycle += rpm / (120.0 * SampleRate);
                if (cycle >= CyclesPerLoop) cycle -= CyclesPerLoop;
                float phase = (float)(cycle / CyclesPerLoop);

                int upper = 1;
                while (upper < RecordedRpm.Length - 1 && rpm > RecordedRpm[upper]) upper++;
                int lower = upper - 1;
                float weight = Math.Clamp((rpm - RecordedRpm[lower]) / (RecordedRpm[upper] - RecordedRpm[lower]), 0f, 1f);
                float signal = Mathf.Lerp(Sample(samples[lower], phase, load), Sample(samples[upper], phase, load), weight);
                block[frame] = new Vector2(signal, signal);
            }
            playback.PushBuffer(block);
        }
        rpm = targetRpm;
        load = targetLoad;
    }

    private static float Sample(short[] recording, float phase, float load)
    {
        int frames = recording.Length / 2;
        float position = phase * frames;
        int index = (int)position % frames;
        int next = (index + 1) % frames;
        float fraction = position - (int)position;
        float coast = Mathf.Lerp(recording[index * 2], recording[next * 2], fraction);
        float power = Mathf.Lerp(recording[index * 2 + 1], recording[next * 2 + 1], fraction);
        return Mathf.Lerp(coast, power, load) / 32768f;
    }

    private static short[][] LoadRecordings()
    {
        return RecordedRpm.Select(rpm =>
        {
            var wave = GD.Load<AudioStreamWav>($"res://assets/audio/road_gt/v8_{rpm}.wav");
            byte[] bytes = wave.Data;
            if (wave.Format != AudioStreamWav.FormatEnum.Format16Bits || !wave.Stereo || bytes.Length < 8 || bytes.Length % 4 != 0)
                throw new InvalidOperationException($"Invalid Engine Sim recording: {rpm} rpm.");
            var samples = new short[bytes.Length / 2];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i * 2, 2));
            return samples;
        }).ToArray();
    }
}
