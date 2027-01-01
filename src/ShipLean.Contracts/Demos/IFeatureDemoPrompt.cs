namespace ShipLean.Contracts.Demos;

public interface IFeatureDemoPrompt
{
    // assets is null for a project with none. The caller adds the prompt's files to the returned text.
    string Render(FeatureDemoData data, FeatureDemoUploadTarget upload, DemoBrand brand, DemoPromptChannel channel, string template, DemoPromptAssets? assets = null);
}
