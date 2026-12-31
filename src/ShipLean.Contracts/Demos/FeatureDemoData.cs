namespace ShipLean.Contracts.Demos;

// What the demo of a finished Feature is made from (D19). Parts is one entry for each Feature covered, the Feature itself first;
// OmittedFeatures are those over FeatureDemoCoverage.MaxFeatures. Anything cut to a limit sets Truncated, so any omitted Feature does.
// Retro holds only the points that belong to none of the Parts, as SprintRetro does for a sprint: no point appears twice.
// A part's Stories holds closed stories and bugs only. Empty with StoriesOmitted 0 means nothing was closed; StoriesOmitted above 0
// means they were cut for size.
public sealed record FeatureDemoData(
    FeatureDemoFeature Feature,
    SprintDemoProject Project,
    IReadOnlyList<SprintDemoFeatureData> Parts,
    SprintDemoRetroData Retro,
    IReadOnlyList<SprintDemoActionLine> ActionItems,
    FeatureDemoDelaySummary DelaySummary,
    IReadOnlyList<FeatureDemoOmittedFeature> OmittedFeatures,
    bool Truncated);
