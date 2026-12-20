namespace ShipLean.Contracts.Demos;

public interface ISprintDemoPrompt
{
    // assets is null for a project with none: the text is then the same as before assets existed.
    string Render(SprintDemoData data, DemoUploadTarget upload, DemoBrand brand, DemoPromptChannel channel, string template, DemoPromptAssets? assets = null);
}
