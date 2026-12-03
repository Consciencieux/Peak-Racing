using System.Numerics;

namespace Racing.Core.Tracks;

public readonly record struct TrackProjection(int Segment, float Along, float Lateral, float DistanceSquared);

/// <summary>Positive curvature is a left turn. Radius is infinite when the centerline is straight.</summary>
public readonly record struct TrackCurvature(float Curvature, float Radius);

/// <summary>A closed, directed path shared by timing, recovery and AI.</summary>
public sealed class LoopTrack
{
    private readonly Vector3[] points;
    private readonly float[] distances;
    public IReadOnlyList<Vector3> Points => points;
    public float Width { get; }
    public float Length => distances[^1];
    public int Count => points.Length;

    public LoopTrack(IEnumerable<Vector3> centerLine, float width)
    {
        points = centerLine.ToArray();
        if (points.Length < 3 || width <= 0) throw new ArgumentException("A closed track needs at least three points and a positive width.");
        Width = width;
        distances = new float[points.Length + 1];
        for (int i = 0; i < points.Length; i++)
        {
            float length = Vector3.Distance(points[i], points[(i + 1) % points.Length]);
            if (length < 0.001f) throw new ArgumentException("Track points must be distinct.");
            distances[i + 1] = distances[i] + length;
        }
    }

    public TrackProjection Project(Vector3 position, int previousSegment = -1, int window = 12)
    {
        int best = 0;
        float bestDistance = float.MaxValue, bestAlong = 0, bestLateral = 0;
        int count = previousSegment < 0 ? points.Length : Math.Min(points.Length, window * 2 + 1);
        int start = previousSegment < 0 ? 0 : previousSegment - window;
        for (int offset = 0; offset < count; offset++)
        {
            int i = (start + offset + points.Length * 2) % points.Length;
            Vector3 a = points[i], segment = points[(i + 1) % points.Length] - a;
            float t = Math.Clamp(Vector3.Dot(position - a, segment) / segment.LengthSquared(), 0, 1);
            Vector3 delta = position - (a + segment * t);
            float distance = delta.LengthSquared();
            if (distance >= bestDistance) continue;
            Vector3 direction = Vector3.Normalize(segment);
            Vector3 right = Vector3.Normalize(Vector3.Cross(direction, Vector3.UnitY));
            best = i;
            bestDistance = distance;
            bestAlong = distances[i] + segment.Length() * t;
            bestLateral = Vector3.Dot(delta, right);
        }
        return new TrackProjection(best, bestAlong, bestLateral, bestDistance);
    }

    public Vector3 PointAt(float along)
    {
        along = WrapDistance(along);
        int i = Array.BinarySearch(distances, along);
        i = i >= 0 ? Math.Min(i, points.Length - 1) : Math.Clamp(~i - 1, 0, points.Length - 1);
        return Vector3.Lerp(points[i], points[(i + 1) % points.Length], (along - distances[i]) / (distances[i + 1] - distances[i]));
    }

    public Vector3 DirectionAt(float along) => Vector3.Normalize(PointAt(along + 0.5f) - PointAt(along - 0.5f));

    public TrackCurvature CurvatureAt(float along)
    {
        // Same circumcircle curvature as RacingLine, without its sign flip.
        // Positive curvature is a left turn.
        const float span = 4f;
        Vector3 previous = PointAt(along - span);
        Vector3 current = PointAt(along);
        Vector3 next = PointAt(along + span);
        Vector3 incoming = current - previous;
        Vector3 outgoing = next - current;
        Vector3 chord = next - previous;
        float crossY = incoming.Z * outgoing.X - incoming.X * outgoing.Z;
        float denominator = incoming.Length() * outgoing.Length() * chord.Length();
        float curvature = denominator > 1e-6f ? 2f * crossY / denominator : 0f;
        float radius = Math.Abs(curvature) > 1e-6f ? 1f / Math.Abs(curvature) : float.PositiveInfinity;
        return new TrackCurvature(curvature, radius);
    }

    public float SignedDistance(float from, float to)
    {
        float half = Length / 2;
        return WrapDistance(to - from + half) - half;
    }

    public float DistanceAt(int segment) => distances[segment];

    private float WrapDistance(float along)
    {
        float wrapped = along % Length;
        return wrapped < 0 ? wrapped + Length : wrapped;
    }
}
