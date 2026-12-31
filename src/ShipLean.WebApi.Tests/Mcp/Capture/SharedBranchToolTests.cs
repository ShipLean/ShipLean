using System.Text.Json;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.Mcp.Work;

namespace ShipLean.WebApi.Tests.Mcp.Capture;

// refine_work_item sets a Feature's shared branch and get_work_item shows it, as Joel on SHIP.
[TestFixture]
public class SharedBranchToolTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [Test]
    public async Task Refine_WhenBranchGiven_ShouldShowItOnTheFeatureAndInHistory()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CaptureAsync(token, "feature");
        (await ItemAsync(token, key)).TryGetProperty("shared_branch", out _).ShouldBeFalse();

        var reply = await RefineAsync(token, key, "feat/12-board");

        reply.IsToolError().ShouldBeFalse();
        reply.Structured().GetProperty("changed").EnumerateArray().Select(c => c.GetString()).ShouldBe(["sharedBranch"]);
        var item = await ItemAsync(token, key);
        item.GetProperty("shared_branch").GetString().ShouldBe("feat/12-board");
        item.GetProperty("tags").GetArrayLength().ShouldBe(0);
        item.GetProperty("history")[0].GetProperty("changes")[0].GetProperty("to").GetString().ShouldBe("feat/12-board");
    }

    [Test]
    public async Task Refine_WhenBranchEmpty_ShouldClearIt()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CaptureAsync(token, "feature");
        await RefineAsync(token, key, "feat/12-board");
        (await ItemAsync(token, key)).GetProperty("shared_branch").GetString().ShouldBe("feat/12-board");

        (await RefineAsync(token, key, "")).IsToolError().ShouldBeFalse();

        (await ItemAsync(token, key)).TryGetProperty("shared_branch", out _).ShouldBeFalse();
    }

    [TestCase("feature", "feat/x; rm -rf .")]
    [TestCase("feature", "-delete")]
    [TestCase("story", "feat/12-board")]
    public async Task Refine_WhenBranchNotAllowed_ShouldReturnValidation(string type, string branch)
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var key = await CaptureAsync(token, type);

        var reply = await RefineAsync(token, key, branch);

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
    }

    private async Task<string> CaptureAsync(string token, string type)
    {
        var reply = await CallToolAsync(token, "capture_work", $$"""{"project":"SHIP","items":[{"type":"{{type}}","title":"Shared branch"}]}""");
        reply.IsToolError().ShouldBeFalse();
        return reply.Structured().GetProperty("items")[0].GetProperty("key").GetString()!;
    }

    private async Task<McpReply> RefineAsync(string token, string key, string branch)
        => await CallToolAsync(token, "refine_work_item", $$"""{"item":"{{key}}","shared_branch":"{{branch}}"}""");

    private async Task<JsonElement> ItemAsync(string token, string key)
        => (await CallToolAsync(token, "get_work_item", $$"""{"key":"{{key}}"}""")).Structured();
}
