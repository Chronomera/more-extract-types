using System.Numerics;

namespace MoreExtractTypes;

internal struct BalancedCrankDrive
{
    internal const float RaiseDegreesPerSecond = 216f;
    private const float LoadPerStrength = 24f;
    private const float EmptyReturnDegreesPerSecond = 38f;
    private const float ReturnDegreesPerMass = 3.5f;
    private const float MaximumReturnDegreesPerSecond = 150f;
    private const float MinimumBeamRadius = 0.075f;
    private const float MinimumSweepSine = 0.01745f; // Approximately one degree.
    private const float BeamSampleHold = 0.16f;

    private Vector2? anchor;
    private float driveSeconds;

    internal float Step(Vector2? beam, float strength, float load, float seconds)
    {
        if (beam is not { } point || !float.IsFinite(point.X) || !float.IsFinite(point.Y) ||
            point.LengthSquared() < MinimumBeamRadius * MinimumBeamRadius)
        {
            anchor = null;
            driveSeconds = 0f;
        }
        else if (anchor is not { } previous)
            anchor = point;
        else
        {
            var cross = previous.X * point.Y - previous.Y * point.X;
            if (Vector2.Dot(previous, point) <= 0f)
            {
                // A jump across the axle cannot be a continuous crank sweep.
                anchor = point;
                driveSeconds = 0f;
            }
            else if (MathF.Abs(cross) >= MinimumSweepSine * MathF.Sqrt(previous.LengthSquared() * point.LengthSquared()))
            {
                anchor = point;
                // Bridge snapshots of a moving beam, and cancel immediately on a reverse sweep.
                driveSeconds = cross < 0f ? BeamSampleHold : 0f;
            }
        }

        var powered = driveSeconds > 0f && strength > 0f && load <= strength * LoadPerStrength;
        driveSeconds = MathF.Max(0f, driveSeconds - seconds);
        var returnSpeed = MathF.Min(EmptyReturnDegreesPerSecond + load * ReturnDegreesPerMass, MaximumReturnDegreesPerSecond);
        return seconds * (powered ? RaiseDegreesPerSecond : -returnSpeed);
    }
}
