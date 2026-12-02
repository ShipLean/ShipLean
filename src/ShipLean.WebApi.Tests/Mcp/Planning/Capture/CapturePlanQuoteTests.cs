using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.TestSupport.TaskChanges;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Capture;

// capture_plan's quote check (PlanQuoteCheck): the Feature Editor plan with a ```quote path=...``` block in its first task's
// brief, previewed against FakeCodeHost's acme/storefront, whose main has web/src/shoot.tsx. The plan's shared branch has no
// files in the fake, so every quote is read on main.
[TestFixture]
public class CapturePlanQuoteTests : McpFixture
{
    private const string Repo = "https://github.com/acme/storefront.git";

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddFakeCodeHost();
    };

    [SetUp]
    public void ActAsJoel() => Host.ActAs(SeedIds.Users.Joel);

    private static string Quote(string path, params string[] lines) => $"\n\n```quote path={path}\n{string.Join('\n', lines)}\n```\n";

    // The Feature Editor plan with the quote appended to its first task's brief, and that task's title.
    private static (JsonObject Arguments, string Task) PlanQuoting(string quote, string? repo = Repo)
    {
        var arguments = PlanFixture.FeatureEditor.Arguments();
        arguments["project"] = "SHIP";
        if (repo is not null)
        {
            arguments["repo"] = repo;
        }
        var task = arguments["stories"]![0]!["tasks"]![0]!.AsObject();
        task["brief"] = task["brief"]!.GetValue<string>() + quote;
        return (arguments, task["title"]!.GetValue<string>());
    }

    private async Task<McpReply> PreviewAsync(JsonObject arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "capture_plan", arguments.ToJsonString());

    private static JsonElement Error(McpReply reply) => reply.Structured().GetProperty("error");

    [Test]
    public async Task CapturePlan_QuotedFileMissing_ShouldBeValidationNamingTaskAndPath()
    {
        var (arguments, task) = PlanQuoting(Quote("web/src/shoot.ts", "export const MaxShots = 12;"));

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("code").GetString().ShouldBe("validation");
        Error(reply).GetProperty("field").GetString().ShouldBe("stories[0].tasks[0].brief");
        var message = Error(reply).GetProperty("message").GetString()!;
        message.ShouldContain($"Task \"{task}\"");
        message.ShouldContain("web/src/shoot.ts, which isn't in acme/storefront");
    }

    [Test]
    public async Task CapturePlan_QuoteNotInFile_ShouldBeValidationNamingTheLine()
    {
        var (arguments, task) = PlanQuoting(Quote("web/src/shoot.tsx", "export const MaxShots = 12;", "if (count > 99) {"));

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("code").GetString().ShouldBe("validation");
        var message = Error(reply).GetProperty("message").GetString()!;
        message.ShouldContain($"Task \"{task}\"");
        message.ShouldContain("web/src/shoot.tsx");
        message.ShouldContain("\"if (count > 99) {\"");
        message.ShouldNotContain("MaxShots");
    }

    [Test]
    public async Task CapturePlan_QuoteOutOfOrder_ShouldBeValidationNamingTheLine()
    {
        var (arguments, _) = PlanQuoting(Quote("web/src/shoot.tsx", "return count;", "export const MaxShots = 12;"));

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("message").GetString()!.ShouldContain("\"export const MaxShots = 12;\"");
    }

    [Test]
    public async Task CapturePlan_QuotesMatch_ShouldPreview()
    {
        var (arguments, _) = PlanQuoting(Quote("web/src/shoot.tsx", "  export const MaxShots = 12;", "", "if (count > MaxShots) {", "return count;"));

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var preview = reply.Structured();
        preview.GetProperty("applied").GetBoolean().ShouldBeFalse();
        preview.GetProperty("warnings").GetArrayLength().ShouldBe(0);
        preview.GetProperty("plan").GetString().ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task CapturePlan_QuoteWithoutRepo_ShouldBeValidationOnRepo()
    {
        var (arguments, _) = PlanQuoting(Quote("web/src/shoot.tsx", "return count;"), repo: null);

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("field").GetString().ShouldBe("repo");
    }

    [Test]
    public async Task CapturePlan_QuoteInAnUnreadableRepo_ShouldPreviewWithARepoWarning()
    {
        var (arguments, _) = PlanQuoting(Quote("web/src/shoot.ts", "anything"), repo: $"github.com/{FakeCodeHost.Secret}");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var warning = reply.Structured().GetProperty("warnings").EnumerateArray().Single();
        warning.GetProperty("field").GetString().ShouldBe("repo");
        warning.GetProperty("message").GetString()!.ShouldContain("repo_unreadable");
    }

    [Test]
    public async Task CapturePlan_QuoteInsideAnotherFence_ShouldNotBeChecked()
    {
        var (arguments, _) = PlanQuoting("\n\n````markdown\n```quote path=web/src/missing.ts\nnothing\n```\n````\n", repo: null);

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
    }
}
