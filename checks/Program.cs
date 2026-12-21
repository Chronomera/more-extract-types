using MoreExtractTypes;

Expect(LiftRules.SelectRegion("Level - Arctic", "McJannek Station", Region.None), Region.Station);
Expect(LiftRules.SelectRegion("Level - Museum", "Museum of Human Art", Region.Academy), Region.Museum);
Expect(LiftRules.SelectRegion("Level - Wizard", "Swiftbroom Academy", Region.Station), Region.Academy);
Expect(LiftRules.SelectRegion("Level - Manor", "Headman Manor", Region.None), Region.Manor);
Expect(LiftRules.SelectRegion("Level - Manor", "Headman Manor", Region.Museum), Region.Manor);
Expect(LiftRules.SelectRegion("Level - Desert", "Sunstone Valley Resort", Region.None), Region.None);
Expect(LiftRules.SelectRegion("Arctic Workshop", "McJannek Station", Region.None), Region.None);
Expect(LiftRules.SelectRegion("Level - Arctic", "Custom winter map", Region.None), Region.None);
Expect(LiftRules.SelectRegion("Custom Cargo Caverns", "Cargo Caverns", Region.Station), Region.Station);
Expect(LiftRules.SelectRegion("Custom Cargo Caverns", "Cargo Caverns", Region.Manor), Region.Manor);
Expect(LiftRules.SelectRegion("Level - Manor", "Custom country estate", Region.None), Region.None);
Expect(LiftRules.SelectRegion("Manor Workshop", "Headman Manor", Region.None), Region.None);

Expect(LiftRules.SelectRegion("Custom", "Custom", (Region)99), Region.None);

var tiles = new bool[3, 3];
Expect(LiftRules.OnlyNeighbor(1, 1, tiles, IsOccupied), -1);
tiles[1, 2] = true;
Expect(LiftRules.OnlyNeighbor(1, 1, tiles, IsOccupied), 0);
tiles[2, 1] = true;
Expect(LiftRules.OnlyNeighbor(1, 1, tiles, IsOccupied), -1);
tiles[0, 1] = true;
Expect(LiftRules.OnlyNeighbor(0, 0, tiles, IsOccupied), 0);
Expect(LiftRules.NativeCredit(999), 0);
Expect(LiftRules.NativeCredit(1_000), 1);
Expect(LiftRules.NativeCredit(2_899), 2);
Console.WriteLine("20 checks passed for map eligibility, optional fallback, placement topology, and native payout units.");
ExtractionChecks.Run();
BalancedCrankChecks.Run();
ConveyorPacingChecks.Run();

var freightKinds = new[] { ExtractionKind.Quantity, ExtractionKind.ValuePrecision, ExtractionKind.WeightPrecision, ExtractionKind.Weighted };
var lastDuration = 0f;
foreach (var kind in freightKinds)
{
    var motion = FreightMotion.For(kind);
    if (motion.Duration <= lastDuration)
        throw new Exception("Each freight mechanism must retain its own ascent time, with the piston fastest.");
    Expect(motion.Progress(0f), 0f);
    Expect(motion.Progress(motion.Duration), 1f);
    var previous = 0f;
    for (var sample = 1; sample < 100; sample++)
    {
        var progress = motion.Progress(motion.Duration * sample / 100f);
        if (progress <= previous || progress >= 1f)
            throw new Exception($"{kind} must travel continuously within its payout endpoint.");
        previous = progress;
    }
    lastDuration = motion.Duration;
}
Console.WriteLine("Freight motion checks passed for launch order, monotonic travel, and exact stops.");

static bool IsOccupied(bool tile) => tile;

static void Expect<T>(T actual, T expected)
{
    if (!EqualityComparer<T>.Default.Equals(actual, expected))
        throw new Exception($"Expected {expected}, got {actual}.");
}

