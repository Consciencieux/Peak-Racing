using System.Globalization;

namespace Racing.Game.Racing;

public static class RaceTime
{
    public static string Format(double seconds)
    {
        long milliseconds = (long)Math.Round(seconds * 1000);
        return string.Create(CultureInfo.InvariantCulture,
            $"{milliseconds / 60000:00}:{milliseconds / 1000 % 60:00}.{milliseconds % 1000:000}");
    }
}
