using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature.Prompt;

// TODO: returns the template as it is; replace it with filling the template from the data, the upload target, the brand and the assets.
public sealed class FeatureDemoPrompt : IFeatureDemoPrompt
{
    public string Render(FeatureDemoData data, FeatureDemoUploadTarget upload, DemoBrand brand, DemoPromptChannel channel, string template, DemoPromptAssets? assets = null)
        => template;
}
