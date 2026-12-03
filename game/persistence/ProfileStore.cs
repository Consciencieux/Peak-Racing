using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using Racing.Game.Controls;

namespace Racing.Game.Persistence;

public sealed class PlayerProfile
{
    public const float DefaultSteeringDeadzone = 0.18f;
    public const float DefaultSteeringResponse = 1.0f;

    public bool Fullscreen { get; set; }
    public bool Automatic { get; set; } = true;
    public bool Abs { get; set; } = true;
    public bool TractionControl { get; set; } = true;
    public bool StabilityControl { get; set; } = true;
    public float Volume { get; set; } = 0.8f;
    public float SteeringDeadzone { get; set; } = DefaultSteeringDeadzone;
    public float SteeringResponse { get; set; } = DefaultSteeringResponse;
    [JsonRequired] public Dictionary<string, BindingOverride> ControlOverrides { get; set; } = new();
    public double? BestRaceLap { get; set; }
    public double? BestTimeTrialLap { get; set; }

    public double? BestLap(bool timeTrial) => timeTrial ? BestTimeTrialLap : BestRaceLap;

    public bool RecordLap(bool timeTrial, double seconds)
    {
        if (!IsLapTime(seconds) || BestLap(timeTrial) is double best && seconds >= best)
            return false;
        if (timeTrial)
            BestTimeTrialLap = seconds;
        else
            BestRaceLap = seconds;
        return true;
    }

    public bool IsValid() =>
        Volume is >= 0 and <= 1 &&
        SteeringDeadzone is >= 0 and <= 0.4f &&
        SteeringResponse is >= 0.5f and <= 2 &&
        (BestRaceLap is null || IsLapTime(BestRaceLap.Value)) &&
        (BestTimeTrialLap is null || IsLapTime(BestTimeTrialLap.Value)) &&
        InputBindings.AreValidOverrides(ControlOverrides);

    private static bool IsLapTime(double seconds) => seconds > 0 && seconds <= TimeSpan.MaxValue.TotalSeconds;
}

public sealed class ProfileStore
{
    private enum ReadResult { Missing, Valid, Damaged, Unavailable }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string path = ProjectSettings.GlobalizePath("user://profile.json");
    private bool primaryIsValid;

    public bool RecoveredBackup { get; private set; }
    public bool NeedsRecovery { get; private set; }
    public bool StorageUnavailable { get; private set; }
    public bool SaveFailed { get; private set; }

    public PlayerProfile Load()
    {
        ReadResult primary = Read(path, out var profile);
        primaryIsValid = primary == ReadResult.Valid;
        if (primaryIsValid) return profile!;

        ReadResult backup = Read(path + ".bak", out profile);
        RecoveredBackup = backup == ReadResult.Valid;
        StorageUnavailable = primary == ReadResult.Unavailable || backup == ReadResult.Unavailable && !RecoveredBackup;
        NeedsRecovery = !RecoveredBackup && !StorageUnavailable &&
            (primary == ReadResult.Damaged || backup == ReadResult.Damaged);
        return profile ?? new PlayerProfile();
    }

    public void Save(PlayerProfile profile)
    {
        if (!NeedsRecovery && !StorageUnavailable) Write(profile);
    }

    public void Recover(PlayerProfile profile)
    {
        if (NeedsRecovery && Write(profile)) NeedsRecovery = false;
    }

    private bool Write(PlayerProfile profile)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var file = new FileStream(temporary, FileMode.CreateNew, System.IO.FileAccess.Write))
            {
                JsonSerializer.Serialize(file, profile, Json);
                file.Flush(flushToDisk: true);
            }
            if (primaryIsValid && File.Exists(path))
                File.Replace(temporary, path, path + ".bak");
            else
                File.Move(temporary, path, overwrite: true);
            primaryIsValid = true;
            RecoveredBackup = false;
            SaveFailed = false;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SaveFailed = true;
            GD.PushWarning($"写入存档失败（{error.Message}）");
            return false;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                GD.PushWarning($"无法清理临时存档（{error.Message}）");
            }
        }
    }

    private static ReadResult Read(string filename, out PlayerProfile? profile)
    {
        profile = null;
        try
        {
            using var file = File.OpenRead(filename);
            var loaded = JsonSerializer.Deserialize<PlayerProfile>(file, Json);
            if (loaded is null || !loaded.IsValid()) return ReadResult.Damaged;
            profile = loaded;
            return ReadResult.Valid;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return ReadResult.Missing;
        }
        catch (JsonException) { return ReadResult.Damaged; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"读取存档失败（{error.Message}）");
            return ReadResult.Unavailable;
        }
    }
}
