namespace ShipLean.Contracts.WorkItems;

// What the measure came to on a day. Met is null when it is not known whether that meets the target.
public sealed record FeatureMeasureResult(string Value, DateOnly On, bool? Met);
