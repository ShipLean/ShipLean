using ModelContextProtocol.Protocol;
using ShipLean.AcceptanceTests.Pages.Demos;
using ShipLean.AcceptanceTests.Pages.Realtime;

namespace ShipLean.AcceptanceTests.Lanes.Demos;

// create_feature_demo hands the filming to the agent that asks: it returns the instructions and an upload link, and starts no agent
// run, though the project has a connection one could start on.
[TestFixture]
public class FeatureDemoToolJourneyTests : FeatureDemoScenario
{
    [Test]
    [CancelAfter(240_000)]
    public async Task CreateFeatureDemoTool_WhenCalled_ShouldHandOver()
    {
        var world = await ArrangeAsync("HAND");
        await AnalyseAsync(world);
        await using var mcp = await ConnectAgentAsync();

        var reply = await CallAsync(mcp, "create_feature_demo", new() { ["feature"] = world.Top.Key });

        var instructions = string.Concat(reply.Content.OfType<TextContentBlock>().Select(block => block.Text));
        instructions.ShouldContain(TopTitle);
        instructions.ShouldContain(ChildTitle);
        var uploadUrl = reply.StructuredContent!.Value.GetProperty("upload_url").GetString()!;

        // The agent films and uploads on the link it was given, and the member sees the demo.
        await UploadAsync(uploadUrl, world, "Filmed by the agent that asked.");
        var demo = new FeatureDemoScreen(Page);
        await demo.OpenAsync(world.ProjectKey, world.Top.Key);
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "ready");
        await Expect(demo.Chapters).ToHaveCountAsync(2);
        await Expect(demo.Script).ToContainTextAsync("Filmed by the agent that asked.");
        await Page.ReloadAsync();
        await Expect(demo.Video).ToHaveCountAsync(1);
    }

    [Test]
    [CancelAfter(240_000)]
    public async Task CreateFeatureDemoTool_WhenCalled_ShouldStartNoSession()
    {
        var world = await ArrangeAsync("HUSH");
        await AnalyseAsync(world);
        await using var mcp = await ConnectAgentAsync();

        await CallAsync(mcp, "create_feature_demo", new() { ["feature"] = world.Top.Key });

        (await SessionsAsync(world)).ShouldBe(0);
        var demo = new FeatureDemoScreen(Page);
        await demo.OpenAsync(world.ProjectKey, world.Top.Key);
        await new LiveStatus(Page).WaitUntilLiveAsync();
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "requested");
        await Expect(demo.StatusMessage).ToHaveTextAsync("The demo is requested.");
        await Page.ReloadAsync();
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "requested");

        // The count does see a session: the button, on the same page, starts one.
        await demo.Create.ClickAsync();
        await Expect(demo.StatusBand).ToHaveAttributeAsync("data-status", "working", new() { Timeout = 30_000 });
        (await SessionsAsync(world)).ShouldBe(1);
    }
}
