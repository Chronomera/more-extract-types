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
            var first = ConveyorPacing.LanePosition(x, 0);
            var last = ConveyorPacing.LanePosition(x, 1);
            var atFirstLanding = ConveyorPacing.FirstReleaseSeconds + ConveyorPacing.LandSeconds;
            Near(ConveyorPacing.ItemTime(atFirstLanding, 1), 0f, "Second item remains in the drawer through the first drop");
            for (var item = 0; item < 2; item++)
            {
                var start = ConveyorPacing.LanePosition(x, item);
                var onBelt = ConveyorPacing.RidePosition(start, outlet, ConveyorPacing.LandSeconds + 1f);
                Near(onBelt - start, ConveyorPacing.BeltSpeed, "Cargo must travel at belt speed");
            }
            Near(ConveyorPacing.RidePosition(first, outlet, ConveyorPacing.ItemTime(arrival - 0.2f, 0)), outlet,
                "First item must reach the outlet before the second");
            Near(ConveyorPacing.RidePosition(last, outlet, ConveyorPacing.ItemTime(arrival - 0.2f, 1)), outlet - 0.12f,
                "Second item must still be in transit before settlement");
            Near(ConveyorPacing.RidePosition(last, outlet, ConveyorPacing.ItemTime(arrival, 1)), outlet,
                "Shipment duration must end at final item arrival");
        }
        Console.WriteLine("Conveyor checks passed for idle belt wrap, staggered drops, matched ride speed and outlet timing in all four slots.");
    }

    private static void Near(float actual, float expected, string check)
    {
        if (MathF.Abs(actual - expected) > 0.0001f)
            throw new InvalidOperationException($"{check}. Expected {expected}, got {actual}.");
    }
}
