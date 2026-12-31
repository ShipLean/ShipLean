using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature.Prompt;

// SprintDemoPrompt's counterpart for one finished Feature, over the same Fill: the same channel parts, asset blocks, brand and data rules.
public sealed class FeatureDemoPrompt : IFeatureDemoPrompt
{
    public string Render(FeatureDemoData data, FeatureDemoUploadTarget upload, DemoBrand brand, DemoPromptChannel channel, string template, DemoPromptAssets? assets = null)
        => SprintDemoPrompt.Fill(
            template,
            channel,
            new DemoPromptFacts(upload.Url, upload.ExpiresAt, upload.MaxVideoBytes, upload.ItemKey, data.Project.Environment, brand, assets),
            new DemoPromptResources("sprint-demo/feature-demo-music.md", "sprint-demo/feature-demo-tools-handover.md"),
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["feature_key"] = SprintDemoPrompt.InText(upload.FeatureKey),
                ["feature_data_json"] = SprintDemoPrompt.DataBlock(data),
            });
}
