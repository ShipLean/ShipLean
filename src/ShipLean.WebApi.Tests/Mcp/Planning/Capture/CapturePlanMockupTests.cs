using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.TestSupport.TaskChanges;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Capture;

// capture_plan's mock-up check (PlanMockupCheck): the Feature Editor plan with its first task made a UI task (its brief names a
// file under src/ShipLean.Client/src/), previewed against FakeCodeHost's acme/storefront, whose main has
// design/screens/board.html. The plan's shared branch has no files in the fake, so every mock-up is read on main.
[TestFixture]
public class CapturePlanMockupTests : McpFixture
{
    private const string Repo = "git@github.com:acme/storefront.git";
    private const string UiLine = "\n\nOwns src/ShipLean.Client/src/features/board/BoardPage.tsx.\n";

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddFakeCodeHost();
    };

    [SetUp]
    public void ActAsJoel() => Host.ActAs(SeedIds.Users.Joel);

    // The Feature Editor plan with the text appended to its first task's brief, and that task's title.
    private static (JsonObject Arguments, string Task) PlanWithFirstBrief(string appended)
    {
        var arguments = PlanFixture.FeatureEditor.Arguments();
        arguments["project"] = "SHIP";
        arguments["repo"] = Repo;
        var task = arguments["stories"]![0]!["tasks"]![0]!.AsObject();
        task["brief"] = task["brief"]!.GetValue<string>() + appended;
        return (arguments, task["title"]!.GetValue<string>());
    }

    private async Task<McpReply> PreviewAsync(JsonObject arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "capture_plan", arguments.ToJsonString());

    private static JsonElement Error(McpReply reply) => reply.Structured().GetProperty("error");

    [Test]
    public async Task CapturePlan_UiTaskWithoutMockup_ShouldBeValidation()
    {
        var (arguments, task) = PlanWithFirstBrief(UiLine);

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("code").GetString().ShouldBe("validation");
        Error(reply).GetProperty("field").GetString().ShouldBe("stories[0].tasks[0].brief");
        var message = Error(reply).GetProperty("message").GetString()!;
        message.ShouldContain($"Task \"{task}\"");
        message.ShouldContain("names no mock-up");
    }

    [Test]
    public async Task CapturePlan_UiTaskMockupNotOnSharedBranch_ShouldBeValidation()
    {
        var (arguments, task) = PlanWithFirstBrief(UiLine + "Match design/screens/board.html and design/screens/board-empty.png.\n");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("field").GetString().ShouldBe("stories[0].tasks[0].brief");
        var message = Error(reply).GetProperty("message").GetString()!;
        message.ShouldContain($"Task \"{task}\" names design/screens/board-empty.png, which isn't in acme/storefront");
        message.ShouldNotContain("board.html");
    }

    [Test]
    public async Task CapturePlan_UiTaskWithMockup_ShouldPreview()
    {
        var (arguments, _) = PlanWithFirstBrief(UiLine + "Match `design/screens/board.html`.\n");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("warnings").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task CapturePlan_UiTaskOptedOut_ShouldPreviewWithWarning()
    {
        var (arguments, task) = PlanWithFirstBrief(UiLine + "\nMock-up: none (no visual change)\n");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var warning = reply.Structured().GetProperty("warnings").EnumerateArray().Single();
        warning.GetProperty("field").GetString().ShouldBe("stories[0].tasks[0].brief");
        warning.GetProperty("message").GetString()!.ShouldContain($"Task \"{task}\"");
    }

    [Test]
    public async Task CapturePlan_UiTaskMockupWithoutRepo_ShouldBeValidationOnRepo()
    {
        var (arguments, _) = PlanWithFirstBrief(UiLine + "Match design/screens/board.html.\n");
        arguments.Remove("repo");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("field").GetString().ShouldBe("repo");
    }
}
