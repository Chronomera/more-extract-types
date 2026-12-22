namespace MoreExtractTypes;

internal static class ConveyorPacing
{
    internal const float BeltSpeed = 0.60f;
    internal const float ReleaseSeconds = 0.24f;
    internal const float AlignSeconds = 0.28f;
    internal const float LandSeconds = AlignSeconds + 0.48f;

    internal static float ItemTime(float shipmentTime) => MathF.Max(0f, shipmentTime - ReleaseSeconds);

    internal static float ShipmentDuration(float slotX, float outletX) =>
        ReleaseSeconds + LandSeconds + (outletX - slotX) / BeltSpeed;

    internal static float LoopDistance(double seconds, float length) => (float)(seconds * BeltSpeed % length);
}
