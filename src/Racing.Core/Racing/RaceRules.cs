using System.Numerics;
using Racing.Core.Tracks;

namespace Racing.Core.Racing;

public enum SurfaceContact { Air, Legal, Mixed, Pit, Off }

internal readonly record struct ShortcutAttempt(
    double Elapsed, double LegalDistance, double DrivenDistance, float PeakSpeed, bool Cut);

public sealed class RacerProgress
{
    internal RacerProgress(int gridPosition) => GridPosition = gridPosition;

    internal int GridPosition { get; }
    internal (Vector3 Position, float Along)? LastSample { get; set; }
    internal int RoutePass { get; set; }
    internal int? LastCountedPass { get; set; }
    internal float OffSeconds { get; set; }
    internal float LastSpeed { get; set; }
    internal ShortcutAttempt? Excursion { get; set; }

    // TORCS tCarRaceInfo._laps: incremented on each forward start-line crossing.
    public int LapCount { get; internal set; }
    public bool Started => LapCount > 0;
    public bool CurrentLapValid { get; internal set; } = true;
    public string? Notice { get; internal set; }
    public double LapStart { get; internal set; }
    public double BestLap { get; internal set; } = double.PositiveInfinity;
    public double FinishTime { get; internal set; } = double.PositiveInfinity;
    public double PenaltyTime { get; internal set; }
    public bool Finished => double.IsFinite(FinishTime);
    public double ResultTime => FinishTime + PenaltyTime;
    public double Distance { get; internal set; }
}

/// <summary>
/// TORCS start-line counting, with race distance tracked across the centerline seam even off the road.
/// </summary>
public sealed class RaceRules
{
    public const float OffSurfaceSeconds = 0.3f;

    // TORCS ReRaceRules uses 0.7 car widths. These routes use curvature in place of TORCS segment types.
    private const float CuttingWidthFactor = 0.7f;
    private const float StraightRadius = 2000f;

    private readonly Dictionary<string, RacerProgress> racers;
    private readonly LoopTrack track;
    private readonly int totalLaps;
    private readonly bool applyRacePenalties;
    private readonly Vector3 start;
    private readonly Vector3 startForward;
    private readonly Vector3 startRight;
    private double previousTime;

    public double Elapsed { get; private set; }

    public RaceRules(LoopTrack track, IEnumerable<string> vehicleIds, int totalLaps, bool applyRacePenalties)
    {
        if (totalLaps < 1) throw new ArgumentOutOfRangeException(nameof(totalLaps));
        this.track = track;
        this.totalLaps = totalLaps;
        this.applyRacePenalties = applyRacePenalties;
        start = track.PointAt(0);
        startForward = track.DirectionAt(0);
        startRight = Vector3.Normalize(Vector3.Cross(startForward, Vector3.UnitY));
        racers = vehicleIds.Select((id, grid) => (id, grid))
            .ToDictionary(entry => entry.id, entry => new RacerProgress(entry.grid));
    }

    public RacerProgress Get(string id) => racers[id];

    public void Advance(double delta)
    {
        previousTime = Elapsed;
        Elapsed += delta;
    }

    public void DiscardLap(string id)
    {
        var racer = racers[id];
        if (racer.LapCount == 0 || racer.Finished) return;
        racer.CurrentLapValid = false;
        racer.Notice = "重置车辆，本圈不计成绩";
    }

    public void EstablishPosition(string id, Vector3 position, TrackProjection projection)
    {
        var racer = racers[id];
        racer.RoutePass = projection.Along > track.Length * 0.5f ? -1 : 0;
        SetPosition(racer, position, projection.Along);
    }

    public void Relocate(string id, Vector3 position, TrackProjection projection)
    {
        var racer = racers[id];
        racer.Excursion = null;
        racer.OffSeconds = 0;
        racer.LastSpeed = 0;
        if (racer.LastSample is { } sample)
            MovePosition(racer, sample.Along, position, projection.Along);
        else
            EstablishPosition(id, position, projection);
    }

    public void Observe(string id, Vector3 position, TrackProjection projection, float delta,
        SurfaceContact contact, bool hitWall, float carWidth, float speed)
    {
        var racer = racers[id];
        if (racer.Finished) return;
        if (racer.LastSample is not { } sample)
        {
            EstablishPosition(id, position, projection);
            racer.LastSpeed = speed;
            return;
        }

        double previousDistance = racer.Distance;
        MovePosition(racer, sample.Along, position, projection.Along);
        int pass = racer.RoutePass + (projection.Along > track.Length * 0.5f ? 1 : 0);
        float fraction = 0f;
        bool counts = (racer.LastCountedPass is null || pass > racer.LastCountedPass) &&
            Math.Abs(track.SignedDistance(0, projection.Along)) <= track.Width &&
            TryCrossStartLine(sample.Position, position, out fraction);

        bool starts = counts && !racer.Started;
        double crossingTime = previousTime + (Elapsed - previousTime) * fraction;
        if (starts)
        {
            racer.LastCountedPass = pass;
            CrossForward(racer, crossingTime);
        }

        // Evaluate contact before a lap is recorded, including on its final tick.
        bool finishes = counts && racer.LapCount == totalLaps && !starts;
        ApplyTrackRules(racer, projection, racer.Distance - previousDistance, Vector3.Distance(sample.Position, position),
            delta, contact, hitWall, carWidth, speed, finishes);
        racer.LastSpeed = speed;

        if (counts && !starts)
        {
            racer.LastCountedPass = pass;
            CrossForward(racer, crossingTime);
        }
    }

    public bool CanFinalize(string id)
    {
        var racer = racers[id];
        // An unfinished driver cannot cross before the current time or have a negative penalty.
        return racer.Finished && (Elapsed >= racer.ResultTime || racers.Values.All(other => other.Finished));
    }

    public int PositionOf(string id)
    {
        var racer = racers[id];
        int place = 1;
        foreach (var other in racers.Values)
        {
            if (other == racer) continue;
            if (other.Finished != racer.Finished)
            {
                if (other.Finished) place++;
                continue;
            }

            int order = racer.Finished
                ? other.ResultTime.CompareTo(racer.ResultTime)
                : racer.Distance.CompareTo(other.Distance);
            if (order < 0 || (order == 0 && other.GridPosition < racer.GridPosition))
                place++;
        }
        return place;
    }

    private void CrossForward(RacerProgress racer, double time)
    {
        racer.LapCount++;
        if (racer.LapCount > 1 && racer.CurrentLapValid)
            racer.BestLap = Math.Min(racer.BestLap, time - racer.LapStart);

        if (racer.LapCount > totalLaps)
        {
            racer.FinishTime = time;
            return;
        }

        racer.CurrentLapValid = true;
        racer.Notice = null;
        racer.LapStart = time;
    }

    private bool TryCrossStartLine(Vector3 from, Vector3 to, out float fraction)
    {
        fraction = 0f;
        float before = Vector3.Dot(from - start, startForward);
        float after = Vector3.Dot(to - start, startForward);
        if (before >= 0f || after < 0f) return false;

        fraction = -before / (after - before);
        Vector3 crossing = Vector3.Lerp(from, to, fraction) - start;
        return Math.Abs(Vector3.Dot(crossing, startRight)) <= track.Width * 0.5f &&
            Math.Abs(crossing.Y) <= 3f;
    }

    private void ApplyTrackRules(RacerProgress racer, TrackProjection projection, double progress, float moved, float delta,
        SurfaceContact contact, bool hitWall, float carWidth, float speed, bool finishes)
    {
        bool offSurface = contact is SurfaceContact.Off or SurfaceContact.Pit;
        float insideLimit = track.Width * 0.5f + carWidth * CuttingWidthFactor;
        TrackCurvature bend = contact == SurfaceContact.Legal && !racer.Excursion.HasValue
            ? default
            : track.CurvatureAt(projection.Along);
        bool cut = contact is (SurfaceContact.Mixed or SurfaceContact.Off or SurfaceContact.Air) &&
            Math.Abs(projection.Lateral) > insideLimit &&
            bend.Radius <= StraightRadius && bend.Curvature * projection.Lateral < 0f;
        racer.OffSeconds = offSurface ? racer.OffSeconds + delta : 0f;

        if (applyRacePenalties && racer.Started)
            CheckShortcut(racer, contact, cut, bend.Radius, insideLimit, progress, moved, delta, speed, finishes);

        if (!racer.CurrentLapValid || !racer.Started) return;
        if (hitWall || cut || racer.OffSeconds >= OffSurfaceSeconds)
        {
            racer.CurrentLapValid = false;
            if (hitWall) racer.Notice = "撞墙，本圈不计成绩";
            else if (cut) racer.Notice = "抄近路，本圈不计成绩";
            else racer.Notice = contact == SurfaceContact.Pit
                ? "驶入维修通道，本圈不计成绩"
                : "超出赛道，本圈不计成绩";
        }
    }

    private static void CheckShortcut(RacerProgress racer, SurfaceContact contact, bool cut, float radius,
        float insideLimit, double progress, float moved, float delta, float speed, bool finishes)
    {
        bool offSurface = cut || contact is SurfaceContact.Off or SurfaceContact.Pit ||
            contact == SurfaceContact.Air && racer.Excursion.HasValue;
        if (!offSurface && !racer.Excursion.HasValue) return;

        // As in TORCS, the innermost permitted radius is the reference for a cut.
        double legalDistance = radius > StraightRadius ? progress : progress * Math.Max(0f, 1f - insideLimit / radius);
        var attempt = racer.Excursion ?? new ShortcutAttempt(0, 0, 0, racer.LastSpeed, false);
        attempt = new ShortcutAttempt(attempt.Elapsed + delta, attempt.LegalDistance + legalDistance,
            attempt.DrivenDistance + moved, Math.Max(attempt.PeakSpeed, speed),
            attempt.Cut || cut || contact == SurfaceContact.Pit);
        if (offSurface && !finishes)
        {
            racer.Excursion = attempt;
            return;
        }
        racer.Excursion = null;
        if (!attempt.Cut || attempt.PeakSpeed <= 0f || attempt.DrivenDistance >= attempt.LegalDistance) return;

        // Use the peak speed as an optimistic legal pace and count the entire excursion, including rejoining.
        double saved = attempt.LegalDistance / attempt.PeakSpeed - attempt.Elapsed;
        if (saved > delta) racer.PenaltyTime += saved;
    }

    private void MovePosition(RacerProgress racer, float from, Vector3 position, float along)
    {
        float change = along - from;
        if (change < -track.Length * 0.5f) racer.RoutePass++;
        else if (change > track.Length * 0.5f) racer.RoutePass--;
        SetPosition(racer, position, along);
    }

    private void SetPosition(RacerProgress racer, Vector3 position, float along)
    {
        racer.LastSample = (position, along);
        racer.Distance = racer.RoutePass * (double)track.Length + along;
    }
}
