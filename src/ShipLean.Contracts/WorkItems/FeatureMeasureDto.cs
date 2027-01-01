namespace ShipLean.Contracts.WorkItems;

// A Feature's measure as the screens read it: FeatureMeasure with the result's day labelled.
public sealed record FeatureMeasureDto(string What, string Today, string Target, string By, string Source, FeatureMeasureResultDto? Result);
