using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using Racing.Game.Controls;
using Racing.Game.Racing;

namespace Racing.Game.Persistence;

public sealed class LapRecords
{
    public double? QuickRace { get; set; }
    public double? TimeTrial { get; set; }
}

public sealed class PlayerProfile
{
    public const float DefaultSteeringDeadzone = 0.18f;

    public bool Fullscreen { get; set; }
    public bool Automatic { get; set; } = true;
    public bool Abs { get; set; } = true;
    public bool TractionControl { get; set; } = true;
    public bool SteeringAssist { get; set; } = true;
    public bool CornerBraking { get; set; } = true;
    public bool BrakingIndicator { get; set; } = true;
    public bool StabilityControl { get; set; } = true;
    public float Volume { get; set; } = 0.8f;
    public float SteeringDeadzone { get; set; } = DefaultSteeringDeadzone;
    [JsonRequired] public Dictionary<string, BindingOverride> ControlOverrides { get; set; } = new();
    public Dictionary<string, LapRecords> CircuitRecords { get; set; } = new();
    public string? ImportedDriver { get; set; }

    public double? BestLap(string circuitId, RaceMode mode) =>
        mode == RaceMode.DriverShowcase ? null
        : CircuitRecords.TryGetValue(circuitId, out var records)
            ? mode == RaceMode.TimeTrial ? records.TimeTrial : records.QuickRace
            : null;

    public bool RecordLap(string circuitId, RaceMode mode, double seconds)
    {
        if (mode == RaceMode.DriverShowcase) return false;
        if (!IsLapTime(seconds) || BestLap(circuitId, mode) is double best && seconds >= best)
            return false;
        if (!CircuitRecords.TryGetValue(circuitId, out var records))
            CircuitRecords[circuitId] = records = new LapRecords();
        if (mode == RaceMode.TimeTrial)
            records.TimeTrial = seconds;
        else
            records.QuickRace = seconds;
        return true;
    }

    public bool IsValid() =>
        Volume is >= 0 and <= 1 &&
        SteeringDeadzone is >= 0 and <= 0.4f &&
        CircuitRecords is not null && CircuitRecords.Values.All(records =>
            records is not null && IsLapTime(records.QuickRace) && IsLapTime(records.TimeTrial)) &&
        InputBindings.AreValidOverrides(ControlOverrides);

    private static bool IsLapTime(double seconds) => seconds > 0 && seconds <= TimeSpan.MaxValue.TotalSeconds;
    private static bool IsLapTime(double? seconds) => seconds is null || IsLapTime(seconds.Value);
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
        if (NeedsRecovery) return;
        if (StorageUnavailable)
        {
            SaveFailed = true;
            return;
        }
        Write(profile);
    }

    public bool TryClear(out PlayerProfile fresh)
    {
        fresh = new PlayerProfile();
        if (!NeedsRecovery || !Write(fresh)) return false;
        NeedsRecovery = false;
        return true;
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
