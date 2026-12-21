using System.Numerics;

namespace MoreExtractTypes;

internal struct BalancedCrankDrive
{
    internal const float RaiseDegreesPerSecond = 216f;
    private const float FullSpeedLoadPerStrength = 12f;
    private const float MaximumLoadPerStrength = 24f;
    private const float EmptyUnwindStart = 55f;
    private const float EmptyUnwindAcceleration = 425f;
    private const float EmptyUnwindLimit = 860f;
    private const float MaximumWeightedMass = 40f;

    private float unwindSpeed;
    internal float BottomImpactSpeed { get; private set; }

    internal float Advance(float height, float travel, float degreesPerUnit, float load, float strength, float seconds)
    {
        BottomImpactSpeed = 0f;
        if (strength > 0f && load <= strength * MaximumLoadPerStrength)
        {
            unwindSpeed = 0f;
            var exertion = Math.Clamp((load / strength - FullSpeedLoadPerStrength) /
                (MaximumLoadPerStrength - FullSpeedLoadPerStrength), 0f, 1f);
            var speed = RaiseDegreesPerSecond * (1f - 0.5f * exertion);
            return MathF.Min(travel, height + speed * seconds / degreesPerUnit);
        }
        if (height <= 0f)
            return 0f;

        var weight = Math.Clamp(load, 0f, MaximumWeightedMass);
        var start = unwindSpeed > 0f ? unwindSpeed : EmptyUnwindStart + 0.8f * weight;
        var limit = EmptyUnwindLimit + 3f * weight;
        var change = (EmptyUnwindAcceleration + 6f * weight) * seconds;
        unwindSpeed = start + Math.Clamp(limit - start, -change, change);
        var turn = (start + unwindSpeed) * 0.5f * seconds;
        var next = MathF.Max(0f, height - turn / degreesPerUnit);
        if (next == 0f)
        {
            BottomImpactSpeed = unwindSpeed / degreesPerUnit;
            unwindSpeed = 0f;
        }
        return next;
    }
}

internal struct BalancedCrankSweep
{
    private const float MinimumBeamRadius = 0.075f;
    private const float MinimumSweepSine = 0.01745f; // Approximately one degree.
    private const float BeamSampleHold = 0.16f;

    private Vector2? anchor;
    private float driveSeconds;

    internal bool Sample(Vector2 beam, float seconds)
    {
        if (!float.IsFinite(beam.X) || !float.IsFinite(beam.Y) || beam.LengthSquared() < MinimumBeamRadius * MinimumBeamRadius)
        {
            anchor = null;
            driveSeconds = 0f;
        }
        else if (anchor is not { } previous)
            anchor = beam;
        else
        {
            var cross = previous.X * beam.Y - previous.Y * beam.X;
            if (Vector2.Dot(previous, beam) <= 0f)
            {
                // A jump across the axle cannot be a continuous crank sweep.
                anchor = beam;
                driveSeconds = 0f;
            }
            else if (MathF.Abs(cross) >= MinimumSweepSine * MathF.Sqrt(previous.LengthSquared() * beam.LengthSquared()))
            {
                anchor = beam;
                // Bridge snapshots of a moving beam, and cancel immediately on a reverse sweep.
                driveSeconds = cross < 0f ? BeamSampleHold : 0f;
            }
        }

        var clockwise = driveSeconds > 0f;
        driveSeconds = MathF.Max(0f, driveSeconds - seconds);
        return clockwise;
    }
}

internal struct BalancedCrankPower(int previousActor)
{
    private int lowestActor;
    private bool previousActorDriving;

    internal float Strength { get; private set; }
    internal int Actor => previousActorDriving ? previousActor : lowestActor;

    internal void Add(float strength, int actor)
    {
        if (!float.IsFinite(strength) || strength <= 0f)
            return;
        Strength += strength;
        if (actor <= 0)
            return;
        if (actor == previousActor)
            previousActorDriving = true;
        if (lowestActor == 0 || actor < lowestActor)
            lowestActor = actor;
    }
}
