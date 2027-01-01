namespace ShipLean.Contracts.WorkItems;

public sealed record FeatureMeasureResultDto(string Value, DateOnly On, string OnLabel, bool? Met);
