using System.Numerics;
using Racing.Core.Tracks;

namespace Racing.Core.Racing;

public sealed class RacerProgress
{
    internal RacerProgress(int gridPosition) => GridPosition = gridPosition;

    internal int GridPosition { get; }
    internal (Vector3 Position, float Along)? LastSample { get; set; }
    internal float CourseAlong { get; set; }
    public bool Started { get; internal set; }
    public int Laps { get; internal set; }
    public int NextCheckpoint { get; internal set; }
    public bool MissedCheckpoint { get; internal set; }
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
    private readonly record struct Crossing(int Index, float Fraction, bool Forward);

    private readonly Dictionary<string, RacerProgress> racers;
    private readonly LoopTrack track;
    private readonly Checkpoint[] checkpoints;
    private readonly int totalLaps;
    private readonly float raceHalfWidth;
    private double previousTime;

    public double Elapsed { get; private set; }

    public RaceRules(LoopTrack track, IEnumerable<string> vehicleIds, int checkpointCount, int totalLaps, float vergeWidth)
    {
        if (checkpointCount < 2 || totalLaps < 1) throw new ArgumentOutOfRangeException();
        this.track = track;
        this.totalLaps = totalLaps;
        raceHalfWidth = track.Width / 2 + vergeWidth;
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
        var (entry, exit) = ActiveSection(racer);
        float reference = (entry + exit) / 2;
        racer.LastSample = (position, projection.Along);
        racer.CourseAlong = reference + track.SignedDistance(reference, projection.Along);
        racer.MissedCheckpoint = false;
        UpdateRaceDistance(racer, projection);
    }

    public void Observe(string id, Vector3 position, TrackProjection projection, bool outsideTrackLimits)
    {
        var racer = racers[id];
        if (racer.Finished) return;

        if (racer.LastSample is not { } sample)
        {
            EstablishPosition(id, position, projection);
            return;
        }

        racer.CourseAlong += track.SignedDistance(sample.Along, projection.Along);
        if (racer.Started) racer.CurrentLapValid &= !outsideTrackLimits;
        ObserveCrossings(racer, sample.Position, position, projection.Along, outsideTrackLimits);
        racer.LastSample = (position, projection.Along);
        UpdateRaceDistance(racer, projection);
    }

    private void ObserveCrossings(RacerProgress racer, Vector3 from, Vector3 to, float along, bool outsideTrackLimits)
    {
        Span<Crossing> crossings = checkpoints.Length <= 32
            ? stackalloc Crossing[checkpoints.Length]
            : new Crossing[checkpoints.Length];
        int count = 0;
        for (int index = 0; index < checkpoints.Length; index++)
        {
            var gate = checkpoints[index];
            float before = Vector3.Dot(from - gate.Center, gate.Forward);
            float after = Vector3.Dot(to - gate.Center, gate.Forward);
            if ((before < 0) == (after < 0)) continue;

            float fraction = -before / (after - before);
            Vector3 atGate = Vector3.Lerp(from, to, fraction) - gate.Center;
            float lateral = MathF.Abs(Vector3.Dot(atGate, gate.Right));
            if (lateral > raceHalfWidth || MathF.Abs(atGate.Y) > 3) continue;

            crossings[count++] = new Crossing(index, fraction, before < 0);
        }

        crossings = crossings[..count];
        if (count > 1) crossings.Sort(static (a, b) => a.Fraction.CompareTo(b.Fraction));
        foreach (var crossing in crossings)
        {
            if (crossing.Index == 0)
            {
                if (!crossing.Forward || racer.NextCheckpoint != 0) continue;
                double time = previousTime + (Elapsed - previousTime) * crossing.Fraction;
                CrossStartLine(racer, time, outsideTrackLimits);
                racer.CourseAlong = track.SignedDistance(0, along);
                if (racer.Finished) break;
                continue;
            }

            if (!racer.Started) continue;
            int afterGate = (crossing.Index + 1) % checkpoints.Length;
            if (crossing.Forward && racer.NextCheckpoint == crossing.Index)
                racer.NextCheckpoint = afterGate;
            else if (!crossing.Forward && racer.NextCheckpoint == afterGate)
                racer.NextCheckpoint = crossing.Index;
            else
                continue;

            float gateAlong = checkpoints[crossing.Index].Along;
            racer.CourseAlong = gateAlong + track.SignedDistance(gateAlong, along);
        }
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

    private void CrossStartLine(RacerProgress racer, double time, bool outsideTrackLimits)
    {
        if (racer.Started)
        {
            if (racer.CurrentLapValid)
                racer.BestLap = Math.Min(racer.BestLap, time - racer.LapStart);
            if (++racer.Laps == totalLaps)
            {
                racer.FinishTime = time;
                return;
            }
        }

        racer.Started = true;
        racer.NextCheckpoint = 1;
        racer.LapStart = time;
        racer.CurrentLapValid = !outsideTrackLimits;
    }

    private (float Entry, float Exit) ActiveSection(RacerProgress racer)
    {
        int next = racer.NextCheckpoint;
        float beforeStart = checkpoints[^1].Along - track.Length;
        if (!racer.Started) return (beforeStart, 0);
        if (next == 0) return (checkpoints[^1].Along, track.Length);
        if (next == 1) return (beforeStart, checkpoints[1].Along);
        return (checkpoints[next - 1].Along, checkpoints[next].Along);
    }

    private void UpdateRaceDistance(RacerProgress racer, TrackProjection projection)
    {
        if (racer.Finished)
        {
            racer.Distance = totalLaps * track.Length;
            return;
        }

        var (entry, exit) = ActiveSection(racer);
        // Allow the centreline projection and the physical gate to disagree briefly in a bend.
        racer.MissedCheckpoint = racer.CourseAlong > exit &&
            (racer.MissedCheckpoint || racer.CourseAlong > exit + track.Width / 2);
        if (projection.DistanceSquared <= raceHalfWidth * raceHalfWidth
            && racer.CourseAlong >= entry && racer.CourseAlong <= exit)
            racer.Distance = racer.Laps * track.Length + racer.CourseAlong;
    }
}
