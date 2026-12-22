using MoreExtractTypes;

internal static class ConveyorPacingChecks
{
    internal static void Run()
    {
        const float beltLength = 11.23f;
        const float outlet = 7.85f;
        var wrapTime = beltLength / ConveyorPacing.BeltSpeed;
        var beforeWrap = ConveyorPacing.LoopDistance(wrapTime - 0.1, beltLength);
        var afterWrap = ConveyorPacing.LoopDistance(wrapTime + 0.1, beltLength);
        Near(beltLength - beforeWrap + afterWrap, ConveyorPacing.BeltSpeed * 0.2f, "Continuous belt motion through loop wrap");

        for (var slot = 0; slot < 4; slot++)
        {
            var x = (slot - 1.5f) * 2.06f;
            var arrival = ConveyorPacing.ShipmentDuration(x, outlet);
            Near(ConveyorPacing.ItemTime(ConveyorPacing.ReleaseSeconds * 0.5f), 0f, "Trapdoors hold the item until the release cue");
            Near(ConveyorPacing.ItemTime(ConveyorPacing.ReleaseSeconds + ConveyorPacing.LandSeconds), ConveyorPacing.LandSeconds,
                "The shipment begins its belt ride after the landing window");
            Near((ConveyorPacing.ItemTime(arrival) - ConveyorPacing.LandSeconds) * ConveyorPacing.BeltSpeed,
                outlet - x, "The full shipment duration covers the slot-to-outlet distance at belt speed");
        }
        Console.WriteLine("Conveyor checks passed for idle belt wrap, single-item release and outlet timing in all four slots.");
    }

    private static void Near(float actual, float expected, string check)
    {
        if (MathF.Abs(actual - expected) > 0.0001f)
            throw new InvalidOperationException($"{check}. Expected {expected}, got {actual}.");
    }
}
