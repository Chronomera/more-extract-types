namespace MoreExtractTypes;

internal static class ConveyorPacing
{
    internal const float BeltSpeed = 0.60f;
    internal const float LaneOffset = 0.255f;
    internal const float FirstReleaseSeconds = 0.24f;
    internal const float ReleaseSpacingSeconds = 1.80f;
    internal const float AlignSeconds = 0.28f;
    internal const float LandSeconds = AlignSeconds + 0.48f;

    internal static float ItemTime(float shipmentTime, int lane) =>
        MathF.Max(0f, shipmentTime - FirstReleaseSeconds - lane * ReleaseSpacingSeconds);

    internal static float LanePosition(float slotX, int lane) => slotX + (lane * 2 - 1) * LaneOffset;

    internal static float RidePosition(float startX, float outletX, float itemTime) =>
        MathF.Min(outletX, startX + MathF.Max(0f, itemTime - LandSeconds) * BeltSpeed);

    internal static float ShipmentDuration(float slotX, float outletX) =>
        FirstReleaseSeconds + ReleaseSpacingSeconds + LandSeconds + (outletX - LanePosition(slotX, 1)) / BeltSpeed;

    internal static float LoopDistance(double seconds, float length) => (float)(seconds * BeltSpeed % length);
}
