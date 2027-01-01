using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.UnitTest.Demos;

// The sprint demo's prompt shares its renderer with the Feature demo's. The goldens in SprintDemoPromptTests hold no asset, so this one
// pins the render with a voice, a picture and a music file, which covers every block the two share.
[TestFixture]
public class SprintDemoPromptUnchangedTests
{
    private static readonly string Fixtures = Path.Combine(RepoPaths.Root, "src", "ShipLean.UnitTest", "Demos", "Fixtures");

    [TestCase(DemoPromptChannel.Handover, "handover")]
    [TestCase(DemoPromptChannel.Session, "session")]
    public void SprintPrompt_WhenRendered_ShouldBeUnchanged(DemoPromptChannel channel, string name)
    {
        var expires = DateTimeOffset.UnixEpoch;
        var data = new SprintDemoData(
            new SprintDemoSprint("Sprint 24", "Coupons v2", new DateOnly(2026, 10, 20), new DateOnly(2026, 11, 2), true),
            new SprintDemoProject("KEY", "Shop", "https://example.com/shop", "main", "Run the app with make dev."),
            [], [], new SprintDemoRetroData([], [], [], []), [], false);
        var upload = new DemoUploadTarget("https://sl.example/api/uploads/demo?token=T", expires, 200L * 1024 * 1024, "BAU-7", "Sprint 24");
        var brand = new DemoBrand(true, "<svg id=\"default-logo\"/>", null, null, null, true, ":root { --color-bg: #e8eef7; }", null);
        var assets = new DemoPromptAssets(
            [
                new DemoPromptAsset("Narrator", DemoAssetKind.Voice, "For anna.", null, "asset-1.safetensors", "https://sl.example/a/1"),
                new DemoPromptAsset("Wide logo", DemoAssetKind.Logo, "Wide frames.", "Brand kit", "asset-2.svg", "https://sl.example/a/2"),
                new DemoPromptAsset("Calm", DemoAssetKind.Music, "Suits sprint demos.", null, "asset-3.mp3", "https://sl.example/a/3"),
            ],
            2,
            expires);

        var text = new SprintDemoPrompt().Render(data, upload, brand, channel, new BuiltInPrompts().Text(PromptKey.SprintDemo), assets);

        text.ShouldBe(File.ReadAllText(Path.Combine(Fixtures, $"sprint-demo-prompt-{name}-assets.golden.md")));
    }
}
