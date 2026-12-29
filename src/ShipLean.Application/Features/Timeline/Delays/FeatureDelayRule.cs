namespace ShipLean.Application.Features.Timeline.Delays;

// What makes the waits of one kind in a Feature, added up, a delay. Both limits are inclusive and compare unrounded hours.
public static class FeatureDelayRule
{
    public const double ShareOfBuild = 0.25;

    public const double MinimumHours = 2;

    public static bool IsDelay(double hours, double buildHours)
        => buildHours > 0 && hours >= MinimumHours && hours >= ShareOfBuild * buildHours;
}
