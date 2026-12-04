using System.IO.Compression;
using Godot;
using Racing.Game.Persistence;
using Racing.Game.Racing;
using Racing.Game.Tracks;

namespace Racing.Game.Tests;

// Run with a full-throttle fixture package, using a renderer for visual policies.
public partial class DriverShowcaseRegression : Node
{
    private RaceSession session = null!;
    private Vector3 start;
    private int ticks;

    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            string zip = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".zip");
            DriverModel model;
            try
            {
                using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                    foreach (string name in new[] { "policy.onnx", "model.json", "observation.json" })
                        archive.CreateEntryFromFile(Path.Combine(args.Single(), name), name);
                model = DriverModels.Load(zip);
            }
            finally { File.Delete(zip); }
            session = new RaceSession(new RaceOptions(CircuitDefinition.All[0], RaceMode.DriverShowcase, 1),
                _ => { }, (_, _, _) => { }, () => { }, model, () => GetTree().Quit(1));
            AddChild(session);
            start = session.GetNode<RigidBody3D>("Player").GlobalPosition;
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (++ticks < 720 || session == null) return;
        float distance = session.GetNode<RigidBody3D>("Player").GlobalPosition.DistanceTo(start);
        GD.Print($"Showcase travelled {distance:F2} m");
        GetTree().Quit(distance > 2 ? 0 : 1);
    }
}
