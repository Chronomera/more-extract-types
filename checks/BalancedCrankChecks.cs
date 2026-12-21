using System.Numerics;
using MoreExtractTypes;

internal static class BalancedCrankChecks
{
    private const float Tick = 0.02f;
    // Measure travel in wheel degrees, using the Balanced room's 10.6 m rise and 6.2 progress units.
    private const float FullTravel = 1_080f * (10.60f / 6.2f);

    internal static void Run()
    {
        var strokes = 0;
        foreach (var phase in new[] { 0f, 90f, 180f, 270f })
        foreach (var radius in new[] { 0.10f, 0.34f, 0.66f })
        foreach (var sweep in new[] { 1.25f, 5.5f })
        foreach (var load in new[] { 0f, 12f, 24f })
        {
            var drive = new BalancedCrankDrive();
            var sweepInput = new BalancedCrankSweep();
            var angle = 100f;
            Require(!sweepInput.Sample(At(phase, radius), Tick), "Initial grab must not raise.");
            for (var i = 1; i <= 36; i++)
            {
                Require(sweepInput.Sample(At(phase - i * sweep, radius), Tick), "Clockwise travel must register at every beam angle and radius.");
                var next = drive.Advance(angle, FullTravel, 1f, load, 1f, Tick);
                Near((next - angle) / Tick, load == 24f ? 108f : 216f, "The driven speed must be constant for the current load");
                angle = next;
            }
            strokes++;
        }

        var sampled = new BalancedCrankSweep();
        sampled.Sample(At(0), Tick);
        for (var i = 0; i < 25; i++)
            Require(sampled.Sample(At(-3f * (i / 5 + 1)), Tick), "A clockwise beam sampled at 10 Hz must stay active between packets.");
        var turning = false;
        for (var i = 0; i < 10; i++)
            turning = sampled.Sample(At(-15), Tick);
        Require(!turning, "A stationary beam must stop raising.");
        Require(sampled.Sample(At(-20), Tick), "Motion must resume after pausing.");
        Require(!sampled.Sample(At(-15), Tick), "A reverse stroke must stop contributing immediately.");
        Require(sampled.Sample(At(-20), Tick), "A fresh clockwise stroke must reengage.");
        sampled = default;
        Require(!sampled.Sample(At(179), Tick), "Regrabbing elsewhere must not inherit motion.");
        Require(!sampled.Sample(At(-1), Tick), "A target jump across the axle must not raise.");
        Require(!sampled.Sample(Vector2.Zero, Tick), "A beam through the axle must stop raising.");

        var firstGrip = new BalancedCrankSweep();
        var secondGrip = new BalancedCrankSweep();
        firstGrip.Sample(At(0), Tick);
        var power = new BalancedCrankPower(7);
        if (firstGrip.Sample(At(-4), Tick))
            power.Add(1f, 7);
        if (secondGrip.Sample(At(45), Tick) || secondGrip.Sample(At(49), Tick))
            power.Add(1f, 2);
        Require(power.Strength == 1f && power.Actor == 7, "An idle or reverse grip must not contribute strength.");
        var heavy = new BalancedCrankDrive();
        Require(heavy.Advance(200f, FullTravel, 1f, 34f, power.Strength, Tick) < 200f,
            "One ordinary grip must not raise a 34-mass load.");

        power = new BalancedCrankPower(power.Actor);
        if (secondGrip.Sample(At(44), Tick))
            power.Add(1f, 2);
        if (firstGrip.Sample(At(-8), Tick))
            power.Add(1f, 7);
        Require(power.Strength == 2f && power.Actor == 7, "An assisting player must increase power without transferring the active lead.");
        Near((heavy.Advance(200f, FullTravel, 1f, 34f, power.Strength, Tick) - 200f) / Tick, 171f,
            "Two active grips must raise a 34-mass load at the loaded speed");
        Near((heavy.Advance(200f, FullTravel, 1f, 34f, 3f, Tick) - 200f) / Tick, 216f,
            "A well-powered heavy load must reach full speed");
        power = new BalancedCrankPower(0);
        power.Add(1f, 7);
        power.Add(1f, 2);
        Require(power.Actor == 2, "Simultaneous input without a continuing driver must pick the lowest actor number.");

        var emptyReturn = MeasureUnwind(0f, 860f);
        var lightReturn = MeasureUnwind(12f, 896f);
        var heavyReturn = MeasureUnwind(48f, 980f);
        Require(emptyReturn.FirstTenth is > 0.65f and < 1.1f && emptyReturn.FullTime < 3.3f,
            "An empty cradle must ease into the fall before reaching the bottom in a little over three seconds.");
        Require(lightReturn.FullTime < emptyReturn.FullTime && heavyReturn.FullTime < lightReturn.FullTime,
            "Higher loads must accelerate the unwind within its bounded speed.");
        Console.WriteLine($"Balanced crank checks passed for {strokes} stroke combinations, sampled and shared input, and strength.");
        Console.WriteLine($"Balanced unwind, first tenth and full return: empty {emptyReturn.FirstTenth:F2}s / {emptyReturn.FullTime:F2}s, " +
            $"12 mass {lightReturn.FirstTenth:F2}s / {lightReturn.FullTime:F2}s, heavy {heavyReturn.FirstTenth:F2}s / {heavyReturn.FullTime:F2}s.");
    }

    private static (float FirstTenth, float FullTime) MeasureUnwind(float load, float limit)
    {
        var drive = new BalancedCrankDrive();
        var angle = FullTravel;
        var initial = drive.Advance(angle, FullTravel, 1f, load, 0f, Tick);
        var startRate = (angle - initial) / Tick;
        Require(startRate is > 50f and < 100f, "Release must start gently at any supported mass.");
        var previousRate = startRate;
        var peak = startRate;
        var firstTenth = 0f;
        var tick = 1;
        angle = initial;
        while (angle > 0f && tick < 500)
        {
            var next = drive.Advance(angle, FullTravel, 1f, load, 0f, Tick);
            var rate = (angle - next) / Tick;
            Require(next >= 0f && next < angle && rate <= limit + 0.02f, "Unwind must remain bounded and travel continuously toward the stop.");
            if (next > 0f)
                Require(rate >= previousRate - 0.02f, "A steady load must accelerate or hold speed until the bottom.");
            previousRate = rate;
            peak = MathF.Max(peak, rate);
            angle = next;
            tick++;
            if (firstTenth == 0f && angle <= FullTravel * 0.9f)
                firstTenth = tick * Tick;
        }
        Require(angle == 0f && drive.BottomImpactSpeed > 800f, "The stop must report the speed before the final tick clamps to the bottom.");
        Require(drive.Advance(angle, FullTravel, 1f, load, 0f, Tick) == 0f && drive.BottomImpactSpeed == 0f,
            "The cradle must stop exactly at the bottom and stay stopped.");
        Near(peak, limit, "The loaded unwind must reach its capped speed");

        var secondRelease = drive.Advance(FullTravel, FullTravel, 1f, load, 0f, Tick);
        Near((FullTravel - secondRelease) / Tick, startRate, "The bottom stop must reset the unwind ramp");
        var recovered = drive.Advance(secondRelease, FullTravel, 1f, load, 10f, Tick);
        Require(recovered > secondRelease && recovered <= FullTravel, "Sufficient clockwise power must reengage immediately without overshooting the top.");
        return (firstTenth, tick * Tick);
    }

    private static void Near(float actual, float expected, string message) =>
        Require(MathF.Abs(actual - expected) < 0.02f, $"{message}. Expected {expected}, got {actual}.");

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
