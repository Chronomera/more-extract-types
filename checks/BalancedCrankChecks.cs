using System.Numerics;
using MoreExtractTypes;

internal static class BalancedCrankChecks
{
    private const float Tick = 0.02f;
    private const float DrivenTurn = BalancedCrankDrive.RaiseDegreesPerSecond * Tick;

    internal static void Run()
    {
        var strokes = 0;
        foreach (var phase in new[] { 0f, 90f, 180f, 270f })
        foreach (var radius in new[] { 0.10f, 0.34f, 0.66f })
        foreach (var sweep in new[] { 1.25f, 5.5f })
        foreach (var load in new[] { 0f, 12f, 24f })
        {
            var drive = new BalancedCrankDrive();
            Require(drive.Step(At(phase, radius), 1f, load, Tick) < 0f, "Initial grab must not raise.");
            for (var i = 1; i <= 36; i++)
                Require(drive.Step(At(phase - i * sweep, radius), 1f, load, Tick) == DrivenTurn,
                    "Clockwise travel must be constant at every beam angle, radius and supported mass.");
            strokes++;
        }

        var sampled = new BalancedCrankDrive();
        sampled.Step(At(0), 1f, 0f, Tick);
        for (var i = 0; i < 25; i++)
            Require(sampled.Step(At(-3f * (i / 5 + 1)), 1f, 0f, Tick) == DrivenTurn,
                "A clockwise beam sampled at 10 Hz must advance continuously between packets.");
        var stopped = 0f;
        for (var i = 0; i < 10; i++)
            stopped = sampled.Step(At(-15), 1f, 0f, Tick);
        Require(stopped < 0f, "A stationary beam must stop raising.");
        Require(sampled.Step(At(-20), 1f, 0f, Tick) == DrivenTurn, "Motion must resume after pausing.");
        Require(sampled.Step(At(-15), 1f, 0f, Tick) < 0f, "A reverse stroke must back-drive immediately.");
        Require(sampled.Step(At(-20), 1f, 0f, Tick) == DrivenTurn, "A fresh clockwise stroke must reengage.");
        Require(sampled.Step(null, 0f, 0f, Tick) < 0f, "Release must back-drive immediately.");
        Require(sampled.Step(At(179), 1f, 0f, Tick) < 0f, "Regrabbing elsewhere must not inherit motion.");
        Require(sampled.Step(At(-1), 1f, 0f, Tick) < 0f, "A target jump across the axle must not raise.");

        var heavy = new BalancedCrankDrive();
        heavy.Step(At(0), 1f, 34f, Tick);
        var rollback = heavy.Step(At(-4), 1f, 34f, Tick);
        Require(rollback < sampled.Step(null, 0f, 0f, Tick), "An overloaded crank must roll back faster than an empty one.");
        Require(heavy.Step(At(-8), 2f, 34f, Tick) == DrivenTurn, "Strength must overcome load at the same fixed speed.");
        Require(heavy.Step(Vector2.Zero, 2f, 34f, Tick) < 0f, "A beam through the axle must stop raising.");
        Console.WriteLine($"Balanced crank checks passed for {strokes} stroke combinations, sampled input, rollback and strength.");
    }

    private static Vector2 At(float degrees, float radius = 0.66f)
    {
        var angle = degrees * MathF.PI / 180f;
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
