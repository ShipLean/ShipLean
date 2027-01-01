namespace ShipLean.Contracts.Demos;

// Finished Features and their demo status. Total counts every match, not only the rows returned.
public sealed record FeatureDemoListDto(int Total, IReadOnlyList<FeatureDemoListRowDto> Rows);
