namespace ShipLean.Contracts.Demos;

// What the demo of a finished Feature is made from (D19). Parts is one entry for each Feature covered, the Feature itself first;
// OmittedFeatures are those over FeatureDemoCoverage.MaxFeatures. Anything cut to a limit sets Truncated.
public sealed record FeatureDemoData(
    FeatureDemoFeature Feature,
    SprintDemoProject Project,
    IReadOnlyList<SprintDemoFeatureData> Parts,
    SprintDemoRetroData Retro,
    IReadOnlyList<SprintDemoActionLine> ActionItems,
    FeatureDemoDelaySummary DelaySummary,
    IReadOnlyList<FeatureDemoOmittedFeature> OmittedFeatures,
    bool Truncated);
