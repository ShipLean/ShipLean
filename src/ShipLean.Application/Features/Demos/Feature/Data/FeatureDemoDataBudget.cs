using ShipLean.Application.Features.Demos.Data;
using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature.Data;

// The sprint demo's size rule over a Feature demo's data: every part stays and is given back what fits, level by level. The retro
// points of no part come last, whole or not at all.
internal static class FeatureDemoDataBudget
{
    public static FeatureDemoData Apply(FeatureDemoData data, int maxBytes = SprintDemoDataBudget.MaxBytes)
    {
        if (SprintDemoDataBudget.Size(data) <= maxBytes)
        {
            return data;
        }

        var none = new SprintDemoRetroData([], [], [], []);
        var (parts, size, whole) = SprintDemoDataBudget.FitFeatures(
            data.Parts, fitted => data with { Parts = fitted, Retro = none, Truncated = true }, maxBytes);
        var keepRetro = whole && size + SprintDemoDataBudget.Size(data.Retro) - SprintDemoDataBudget.Size(none) <= maxBytes;
        return data with { Parts = parts, Retro = keepRetro ? data.Retro : none, Truncated = true };
    }
}
