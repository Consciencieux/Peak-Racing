using System.Numerics;
using Racing.Core.Tracks;

namespace Racing.Core.Racing;

public sealed class RacerProgress
{
    internal RacerProgress(int gridPosition) => GridPosition = gridPosition;

    internal int GridPosition { get; }
    internal Vector3? LastPosition { get; set; }
    public bool Started { get; internal set; }
    public int Laps { get; internal set; }
    public int NextCheckpoint { get; internal set; }
    public bool CurrentLapValid { get; internal set; } = true;
    public double LapStart { get; internal set; }
    public double BestLap { get; internal set; } = double.PositiveInfinity;
    public double FinishTime { get; internal set; } = double.PositiveInfinity;
    public bool Finished => double.IsFinite(FinishTime);
    public float Distance { get; internal set; }
}

public sealed class RaceRules
{
    private readonly record struct Checkpoint(float Along, Vector3 Center, Vector3 Forward, Vector3 Right);

    private readonly Dictionary<string, RacerProgress> racers;
    private readonly LoopTrack track;
    private readonly Checkpoint[] checkpoints;
    private readonly int totalLaps;
    private readonly float trackLimitSquared;
    private double previousTime;

    public double Elapsed { get; private set; }

    public RaceRules(LoopTrack track, IEnumerable<string> vehicleIds, int checkpointCount, int totalLaps)
    {
        if (checkpointCount < 2 || totalLaps < 1) throw new ArgumentOutOfRangeException();
        this.track = track;
        this.totalLaps = totalLaps;
        float trackLimit = track.Width / 2 + 0.15f;
        trackLimitSquared = trackLimit * trackLimit;
        racers = vehicleIds.Select((id, grid) => (id, grid))
            .ToDictionary(entry => entry.id, entry => new RacerProgress(entry.grid));

        checkpoints = new Checkpoint[checkpointCount];
        for (int index = 0; index < checkpointCount; index++)
        {
            float along = track.Length * index / checkpointCount;
            Vector3 forward = track.DirectionAt(along);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
            checkpoints[index] = new Checkpoint(along, track.PointAt(along), forward, right);
        }
    }

    public RacerProgress Get(string id) => racers[id];
    public float CheckpointDistance(int index) => checkpoints[index].Along;

    public void Advance(double delta)
    {
        previousTime = Elapsed;
        Elapsed += delta;
    }

    public void InvalidateLap(string id)
    {
        var racer = racers[id];
        if (racer.Started && !racer.Finished) racer.CurrentLapValid = false;
    }

    public void EstablishPosition(string id, Vector3 position, TrackProjection projection)
    {
        var racer = racers[id];
        racer.LastPosition = position;
        racer.Distance = RaceDistance(racer, projection.Along);
    }

    public void Observe(string id, Vector3 position, TrackProjection projection)
    {
        var racer = racers[id];
        if (racer.Finished) return;

        if (racer.LastPosition is Vector3 from)
        {
            var checkpoint = checkpoints[racer.NextCheckpoint];
            float before = Vector3.Dot(from - checkpoint.Center, checkpoint.Forward);
            float after = Vector3.Dot(position - checkpoint.Center, checkpoint.Forward);
            if (before < 0 && after >= 0)
            {
                float fraction = -before / (after - before);
                var crossing = Vector3.Lerp(from, position, fraction) - checkpoint.Center;
                if (MathF.Abs(Vector3.Dot(crossing, checkpoint.Right)) <= track.Width / 2 &&
                    MathF.Abs(crossing.Y) <= 3)
                    PassCheckpoint(racer, previousTime + (Elapsed - previousTime) * fraction);
            }
        }

        if (racer.Started && !racer.Finished && projection.DistanceSquared > trackLimitSquared)
            racer.CurrentLapValid = false;
        racer.LastPosition = position;
        racer.Distance = RaceDistance(racer, projection.Along);
    }

    public int PositionOf(string id)
    {
        var racer = racers[id];
        int place = 1;
        foreach (var other in racers.Values)
        {
            if (other.Finished != racer.Finished)
            {
                if (other.Finished) place++;
                continue;
            }

            int order = racer.Finished
                ? other.FinishTime.CompareTo(racer.FinishTime)
                : racer.Distance.CompareTo(other.Distance);
            if (order < 0 || (order == 0 && other.GridPosition < racer.GridPosition))
                place++;
        }
        return place;
    }

    private void PassCheckpoint(RacerProgress racer, double time)
    {
        if (racer.NextCheckpoint == 0)
        {
            if (racer.Started)
            {
                if (racer.CurrentLapValid) racer.BestLap = Math.Min(racer.BestLap, time - racer.LapStart);
                if (++racer.Laps == totalLaps) racer.FinishTime = time;
            }

            racer.Started = true;
            racer.LapStart = time;
            racer.CurrentLapValid = true;
        }

        racer.NextCheckpoint = (racer.NextCheckpoint + 1) % checkpoints.Length;
    }

    private float RaceDistance(RacerProgress racer, float along)
    {
        if (racer.Finished) return totalLaps * track.Length;
        if (!racer.Started) return Math.Min(0, track.SignedDistance(0, along));

        int next = racer.NextCheckpoint;
        int previous = (next + checkpoints.Length - 1) % checkpoints.Length;
        float start = checkpoints[previous].Along;
        float end = next == 0 ? track.Length : checkpoints[next].Along;
        // Unwrap the projection about the current sector to keep the start-line seam continuous.
        float center = (start + end) / 2;
        float lapDistance = center + track.SignedDistance(center, along);
        return racer.Laps * track.Length + Math.Clamp(lapDistance, start, end);
    }
}
