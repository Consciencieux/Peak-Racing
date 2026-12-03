using System.Numerics;
using System.Text.Json;
using Racing.Core.Racing;
using Racing.Core.Tracks;

int failed = 0;

void Expect(bool condition, string message)
{
    if (condition) return;
    failed++;
    Console.Error.WriteLine(message);
}

LoopTrack Circle(float radius, float width, int count)
{
    var points = new Vector3[count];
    for (int i = 0; i < count; i++)
    {
        float angle = i * MathF.Tau / count;
        points[i] = new Vector3(radius * MathF.Cos(angle), 0, radius * MathF.Sin(angle));
    }
    return new LoopTrack(points, width);
}

Vector3 Offset(LoopTrack track, float along, float lateral)
{
    Vector3 forward = track.DirectionAt(along);
    Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
    return track.PointAt(along) + right * lateral;
}

var hints = new Dictionary<(RaceRules Rules, string Id), int>();

void Drive(RaceRules rules, string id, LoopTrack track, float along, float lateral, float delta,
    SurfaceContact contact = SurfaceContact.Legal, bool wall = false)
{
    Vector3 position = Offset(track, along, lateral);
    var key = (rules, id);
    int hint = hints.GetValueOrDefault(key, -1);
    var projection = hint < 0 ? track.Project(position) : track.Project(position, hint);
    hints[key] = projection.Segment;
    rules.Advance(delta);
    rules.Observe(id, position, projection, delta, contact, wall, carWidth: 2f, speed: 20f);
}

var circle = Circle(40, 12, 200);
var bend = circle.CurvatureAt(0);
Expect(Math.Abs(bend.Radius - 40f) < 2f, $"circle radius {bend.Radius}, expected about 40");
Expect(bend.Curvature < 0f, "this circle is a right turn");

var brief = new RaceRules(circle, ["a"], 3, false);
Drive(brief, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(brief, "a", circle, 2, 0, 0.1f, SurfaceContact.Off);
Expect(brief.Get("a").Started && brief.Get("a").CurrentLapValid, "leaving the road for less than 0.3 s keeps the lap");

var trial = new RaceRules(circle, ["a"], 3, false);
Drive(trial, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(trial, "a", circle, 2, 0, RaceRules.OffSurfaceSeconds, SurfaceContact.Off);
Expect(!trial.Get("a").CurrentLapValid && trial.Get("a").Notice == "超出赛道，本圈不计成绩" && trial.Get("a").PenaltyTime == 0,
    "staying off the road invalidates a time-trial lap without a penalty");

var pit = new RaceRules(circle, ["a"], 3, false);
Drive(pit, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(pit, "a", circle, 2, 0, RaceRules.OffSurfaceSeconds, SurfaceContact.Pit);
Expect(!pit.Get("a").CurrentLapValid && pit.Get("a").Notice == "驶入维修通道，本圈不计成绩",
    "the pit lane invalidates the lap on its own");

var wide = new RaceRules(circle, ["a"], 3, true);
Drive(wide, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(wide, "a", circle, 2, 0, 0.01f);
Drive(wide, "a", circle, 6, -9, 0.4f, SurfaceContact.Off);
Drive(wide, "a", circle, 8, 0, 0.1f);
Expect(!wide.Get("a").CurrentLapValid && wide.Get("a").PenaltyTime == 0,
    "running wide invalidates the lap without adding time");

var walled = new RaceRules(circle, ["a"], 3, false);
Drive(walled, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(walled, "a", circle, 2, 0, 0.01f, wall: true);
Expect(walled.Get("a").Started, "crossing the start line starts the lap");
Expect(!walled.Get("a").CurrentLapValid && walled.Get("a").Notice == "撞墙，本圈不计成绩", "a wall ends the timed lap in practice");

var raceWall = new RaceRules(circle, ["a"], 3, true);
Drive(raceWall, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(raceWall, "a", circle, 2, 0, 0.01f, wall: true);
Expect(!raceWall.Get("a").CurrentLapValid && raceWall.Get("a").Notice == "撞墙，本圈不计成绩",
    "a race wall keeps the lap off the best list and names the cause");

var yoyo = new RaceRules(circle, ["a"], 1, false);
Drive(yoyo, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(yoyo, "a", circle, 2, 0, 0.01f);
Expect(yoyo.Get("a").LapCount == 1 && !double.IsFinite(yoyo.Get("a").BestLap), "the first crossing starts the lap");
Drive(yoyo, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(yoyo, "a", circle, 2, 0, 0.01f);
Expect(yoyo.Get("a").LapCount == 1 && !yoyo.Get("a").Finished, "reversing through the line cancels the next forward crossing");

var clean = new RaceRules(circle, ["a"], 1, false);
float step = 2f;
float cursor = circle.Length - 2f;
Drive(clean, "a", circle, cursor, 0, 0.05f);
for (int lap = 0; lap < 2; lap++)
{
    float travelled = 0f;
    while (travelled < circle.Length)
    {
        travelled += step;
        cursor = (cursor + step) % circle.Length;
        Drive(clean, "a", circle, cursor, 0, 0.05f);
    }
}
Expect(clean.Get("a").Finished && double.IsFinite(clean.Get("a").BestLap) && clean.Get("a").CurrentLapValid,
    "one clean lap finishes a one-lap session and keeps the time");

var relocated = new RaceRules(circle, ["a"], 1, false);
Drive(relocated, "a", circle, circle.Length - 2, 0, 0.01f);
Drive(relocated, "a", circle, 8, 0, 0.01f);
relocated.DiscardLap("a");
Expect(relocated.Get("a").Notice == "重置车辆，本圈不计成绩", "reset names itself as the reason");
var back = circle.Project(Offset(circle, circle.Length - 6, 0));
relocated.Relocate("a", Offset(circle, circle.Length - 6, 0), back);
Drive(relocated, "a", circle, 4, 0, 0.01f);
Expect(relocated.Get("a").LapCount == 1 && !relocated.Get("a").Finished,
    "resetting behind the line does not complete the lap");

CheckStreet();

var ranked = new RaceRules(circle, ["leader", "trailer"], 2, true);
Drive(ranked, "leader", circle, 30, 0, 0.01f);
Drive(ranked, "trailer", circle, 10, 0, 0.01f);
Expect(ranked.PositionOf("leader") == 1 && ranked.PositionOf("trailer") == 2, "position follows distance from the start line");

if (failed == 0)
{
    Console.WriteLine("Race rule checks passed");
    return;
}

Console.Error.WriteLine($"{failed} race rule checks failed");
Environment.Exit(1);

void CheckStreet()
{
    string? path = null;
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
    {
        string candidate = Path.Combine(dir.FullName, "game", "tracks", "street_1", "StreetOneRoute.json");
        if (File.Exists(candidate))
        {
            path = candidate;
            break;
        }
    }
    Expect(path != null, "Street 1 centerline is available");
    if (path == null) return;

    using var json = JsonDocument.Parse(File.ReadAllText(path));
    var points = json.RootElement.GetProperty("centerline").EnumerateArray()
        .Select(point => new Vector3(point[0].GetSingle(), point[1].GetSingle(), point[2].GetSingle()));
    var street = new LoopTrack(points, json.RootElement.GetProperty("width").GetSingle());
    float half = street.Width / 2f;
    foreach ((float offset, bool counts) in new[] { (0f, true), (half - 1f, true), (half + 4f, false) })
    {
        var crossing = new RaceRules(street, ["a"], 2, false);
        float along = street.Length - 10f;
        Drive(crossing, "a", street, along, offset, 0.05f);
        for (int i = 0; i < 12; i++)
        {
            along = (along + 2f) % street.Length;
            Drive(crossing, "a", street, along, offset, 0.05f);
        }
        Expect(crossing.Get("a").Started == counts,
            $"crossing {offset:0.0} m from the Street 1 centerline {(counts ? "counts" : "does not count")}");
    }
}
