using ShipLean.Contracts.Demos;

namespace ShipLean.WebApi.Tests.Demos;

// A prompt that is just the upload link, so a test can read the token out of the delivery. Throws while Fail is set.
internal sealed class FeatureUploadUrlPrompt : IFeatureDemoPrompt
{
    public volatile bool Fail;

    public string Render(FeatureDemoData data, FeatureDemoUploadTarget upload, DemoBrand brand, DemoPromptChannel channel, string template, DemoPromptAssets? assets = null)
        => Fail ? throw new InvalidOperationException("The prompt failed.") : $"Upload to {upload.Url}";
}
