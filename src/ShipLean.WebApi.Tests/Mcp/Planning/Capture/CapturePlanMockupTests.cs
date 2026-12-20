using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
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

    // A Feature as the person would make it, and a file attached to it.
    private async Task<string> CreateFeatureAsync(string title)
    {
        using var scope = Host.Services.CreateScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<IWorkItemStore>().CreateAsync(
            new WorkItemCreate(SeedIds.Projects.Ship, WorkItemTypeId.Feature, title, null, null, new WorkItemChanges()) { Goal = "A goal." },
            WriteOptions.User);
        return outcome.Written!.Key;
    }

    private async Task<Guid> AttachAsync(string key, string name, string contentType = "image/png")
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await connection.QuerySingleAsync<Guid>("SELECT id FROM work_item WHERE key = @key", new { key });
        using var scope = Host.Services.CreateScope();
        await using var content = new MemoryStream([1, 2, 3]);
        return (await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().AddAsync(id, name, contentType, content)).Id;
    }

    private async Task RemoveFileAsync(Guid attachmentId)
    {
        using var scope = Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().ArchiveAsync(attachmentId);
    }

    // The plan lands under the Feature, and the first task's brief names the mock-up line.
    private static (JsonObject Arguments, string Task) PlanOnFeature(string key, string mockupLine, string? repo = Repo)
    {
        var (arguments, task) = PlanWithFirstBrief(UiLine + mockupLine + "\n");
        arguments["feature"] = new JsonObject { ["key"] = key };
        if (repo is null)
        {
            arguments.Remove("repo");
        }
        else
        {
            arguments["repo"] = repo;
        }
        return (arguments, task);
    }

    [Test]
    public async Task CapturePlan_MockupFileOnTheFeature_ShouldPreviewWithoutWarning()
    {
        var key = await CreateFeatureAsync("Has a mock-up");
        await AttachAsync(key, "board.png");
        var (arguments, _) = PlanOnFeature(key, "Mock-up: `board.png`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("warnings").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task CapturePlan_MockupFileOnTheFeatureWithoutRepo_ShouldPreviewWithoutWarning()
    {
        var key = await CreateFeatureAsync("Has a mock-up, no repo");
        await AttachAsync(key, "board.png");
        await AttachAsync(key, "board.html", "text/html");
        var (arguments, _) = PlanOnFeature(key, "Mock-up: `board.png`, `board.html`", repo: null);

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("warnings").GetArrayLength().ShouldBe(0);
    }

    // The address is refused as repo_unreadable: the instance has no connection for the host.
    private const string UnconfiguredHostRepo = "git.example.test/acme/ship";

    private static string SecretRepo => $"github.com/{FakeCodeHost.Secret}";

    // A plan whose first task names a design/ path, so reading it on the Secret repo answers Unreadable, and whose second task
    // names the mock-up line.
    private static (JsonObject Arguments, string SecondTask) PlanWithAnUnreadableReadThenFeatureFile(string key, string mockupLine)
    {
        var (arguments, _) = PlanOnFeature(key, "Mock-up: `design/screens/board.html`", SecretRepo);
        var second = arguments["stories"]![0]!["tasks"]![1]!.AsObject();
        second["brief"] = second["brief"]!.GetValue<string>() + UiLine + mockupLine + "\n";
        return (arguments, second["title"]!.GetValue<string>());
    }

    [Test]
    public async Task CapturePlan_MockupFileOnTheFeatureWhenTheAddressIsUnreadable_ShouldPreviewWithTheRepoWarning()
    {
        var key = await CreateFeatureAsync("Has a mock-up, host not configured");
        await AttachAsync(key, "board.png");
        var (arguments, _) = PlanOnFeature(key, "Mock-up: `board.png`\n\nSee design/screens/board.html.", repo: UnconfiguredHostRepo);

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var warning = reply.Structured().GetProperty("warnings").EnumerateArray().Single();
        warning.GetProperty("field").GetString().ShouldBe("repo");
        warning.GetProperty("message").GetString()!.ShouldContain("repo_unreadable");
    }

    [Test]
    public async Task CapturePlan_MissingMockupFileWhenTheAddressIsUnreadable_ShouldBeValidation()
    {
        var key = await CreateFeatureAsync("Lacks a mock-up, host not configured");
        await AttachAsync(key, "board.png");
        var (arguments, task) = PlanOnFeature(key, "Mock-up: `bord.png`", repo: UnconfiguredHostRepo);

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("message").GetString()!.ShouldContain($"Task \"{task}\" names the mock-up bord.png, which isn't attached to {key}.");
    }

    [Test]
    public async Task CapturePlan_MockupFileOnTheFeatureAfterAnUnreadableRead_ShouldPreviewWithTheRepoWarning()
    {
        var key = await CreateFeatureAsync("Has a mock-up, read unreadable");
        await AttachAsync(key, "board.png");
        var (arguments, _) = PlanWithAnUnreadableReadThenFeatureFile(key, "Mock-up: `board.png`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var warning = reply.Structured().GetProperty("warnings").EnumerateArray().Single();
        warning.GetProperty("field").GetString().ShouldBe("repo");
        warning.GetProperty("message").GetString()!.ShouldContain("repo_unreadable");
    }

    [Test]
    public async Task CapturePlan_MissingMockupFileAfterAnUnreadableRead_ShouldBeValidationForTheLaterTask()
    {
        var key = await CreateFeatureAsync("Lacks a mock-up, read unreadable");
        await AttachAsync(key, "board.png");
        var (arguments, secondTask) = PlanWithAnUnreadableReadThenFeatureFile(key, "Mock-up: `bord.png`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("field").GetString().ShouldBe("stories[0].tasks[1].brief");
        Error(reply).GetProperty("message").GetString()!.ShouldContain($"Task \"{secondTask}\" names the mock-up bord.png, which isn't attached to {key}.");
    }

    [TestCase("- Mock-up: `board.png`")]
    [TestCase("**Mock-up:** `board.png`")]
    [TestCase("**Mock-up**: `board.png`")]
    [TestCase("  * mock-up: `board.png`")]
    public async Task CapturePlan_MockupLineWithAListMarkOrBold_ShouldBeRead(string line)
    {
        var key = await CreateFeatureAsync("Has a mock-up on a marked line");
        var (arguments, task) = PlanOnFeature(key, line);

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("message").GetString()!.ShouldContain($"Task \"{task}\" names the mock-up board.png, which isn't attached to {key}.");
    }

    [Test]
    public async Task CapturePlan_MockupFileNamedInOtherLetterCase_ShouldPreview()
    {
        var key = await CreateFeatureAsync("Has a mock-up in capitals");
        await AttachAsync(key, "Board.PNG");
        var (arguments, _) = PlanOnFeature(key, "Mock-up: `board.png`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
    }

    [Test]
    public async Task CapturePlan_MockupFileMissingFromTheFeature_ShouldNameItOncePerTask()
    {
        var key = await CreateFeatureAsync("Lacks a mock-up");
        await AttachAsync(key, "board.png");
        var (arguments, task) = PlanOnFeature(key, "Mock-up: `board.png`, `board-empty.png`, `Board-Empty.png`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("field").GetString().ShouldBe("stories[0].tasks[0].brief");
        var message = Error(reply).GetProperty("message").GetString()!;
        message.ShouldContain($"Task \"{task}\" names the mock-up board-empty.png, which isn't attached to {key}. Attach it with attach_file, or fix the name.");
        message.Split("names the mock-up").Length.ShouldBe(2);
        message.ShouldNotContain("names the mock-up board.png");
    }

    [Test]
    public async Task CapturePlan_MockupFileRemovedFromTheFeature_ShouldBeValidation()
    {
        var key = await CreateFeatureAsync("Removed its mock-up");
        await RemoveFileAsync(await AttachAsync(key, "board.png"));
        var (arguments, _) = PlanOnFeature(key, "Mock-up: `board.png`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("message").GetString()!.ShouldContain("names the mock-up board.png, which isn't attached to");
    }

    [Test]
    public async Task CapturePlan_MockupFileOnAnotherFeature_ShouldBeValidation()
    {
        var key = await CreateFeatureAsync("Plans here");
        var other = await CreateFeatureAsync("Holds the file");
        await AttachAsync(other, "board.png");
        var (arguments, _) = PlanOnFeature(key, "Mock-up: `board.png`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("message").GetString()!.ShouldContain($"which isn't attached to {key}.");
    }

    [Test]
    public async Task CapturePlan_MockupThatIsAPdf_ShouldBeValidation()
    {
        var key = await CreateFeatureAsync("Has a pdf");
        await AttachAsync(key, "board.pdf", "application/pdf");
        var (arguments, task) = PlanOnFeature(key, "Mock-up: `board.pdf`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("message").GetString()!.ShouldContain($"Task \"{task}\" changes UI");
        Error(reply).GetProperty("message").GetString()!.ShouldContain("names no mock-up");
    }

    [Test]
    public async Task CapturePlan_MockupFileOnANewFeature_ShouldBeValidationToCreateTheFeatureFirst()
    {
        var (arguments, task) = PlanWithFirstBrief(UiLine + "Mock-up: `board.png`\n");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("message").GetString()!.ShouldContain(
            $"Task \"{task}\" names the mock-up board.png, but the Feature doesn't exist yet. Create it with create_feature, attach the mock-up, and pass its key.");
    }

    [Test]
    public async Task CapturePlan_MockupFileOnTheFeatureAndAMissingDesignPath_ShouldBeRefusedForThePathOnly()
    {
        var key = await CreateFeatureAsync("Has one of two");
        await AttachAsync(key, "board.png");
        var (arguments, task) = PlanOnFeature(key, "Mock-up: `board.png`, `design/screens/board-empty.png`");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        var message = Error(reply).GetProperty("message").GetString()!;
        message.ShouldContain($"Task \"{task}\" names design/screens/board-empty.png, which isn't in acme/storefront");
        message.ShouldNotContain("names the mock-up");
    }

    [Test]
    public async Task CapturePlan_UiTaskWithoutMockup_ShouldAskForTheMockupLineBeforeADesignPath()
    {
        var (arguments, _) = PlanWithFirstBrief(UiLine);

        var message = Error(await PreviewAsync(arguments)).GetProperty("message").GetString()!;

        message.IndexOf("Mock-up:", StringComparison.Ordinal).ShouldBeLessThan(message.IndexOf("design/", StringComparison.Ordinal));
    }
}
