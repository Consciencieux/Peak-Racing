namespace Racing.Game.Tracks;

public sealed record CircuitDefinition(string Id, string Name, string ScenePath)
{
    public static IReadOnlyList<CircuitDefinition> All { get; } =
    [
        new("street_1", "Street 1", "res://tracks/street_1/StreetOneCircuit.tscn"),
        new("pinabashi", "Pinabashi Park", "res://tracks/pinabashi/PinabashiCircuit.tscn")
    ];
}
