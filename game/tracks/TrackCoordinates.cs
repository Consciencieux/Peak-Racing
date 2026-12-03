using Godot;
using NVector3 = System.Numerics.Vector3;

namespace Racing.Game.Tracks;

internal static class TrackCoordinates
{
    public static Vector3 ToGodot(NVector3 point) => new(point.X, point.Y, point.Z);

    public static NVector3 ToNumerics(Vector3 point) => new(point.X, point.Y, point.Z);
}
