using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.TaskChanges;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.TestSupport.TaskChanges;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Capture;

// capture_plan's owned spec check (PlanOwnedSpecCheck): the Feature Editor plan with owned_files on its first task, previewed
// against a repository whose main holds a board page with a desktop and a phone spec, two helpers with vitest tests and a
// component with no spec. The plan's shared branch, feat/2-feature-editor, exists only in the tests that Put it.
[TestFixture]
public class CapturePlanOwnedFilesTests : McpFixture
{
    private const string Repo = "https://github.com/acme/storefront.git";
    private const string SharedBranch = "feat/2-feature-editor";
    private const string Board = "web/src/board/BoardPage";
    private const string Retro = "phone/src/retro/RetroView";
    private const string Points = "web/src/board/points";
    private const string UsePoints = "web/src/board/usePoints";
    private const string NoSpec = "web/src/board/NoMatch.tsx";

    private readonly ListedFilesCodeHost _codeHost = new(new FakeCodeHost());

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.RemoveAll<ICodeHost>();
        services.AddSingleton<ICodeHost>(_codeHost);
    };

    [SetUp]
    public void ArrangeRepository()
    {
        Host.ActAs(SeedIds.Users.Joel);
        _codeHost.Reset();
        _codeHost.Put("main",
            $"{Board}.tsx", $"{Board}.spec.tsx", $"{Board}.phone.spec.tsx",
            $"{Retro}.tsx", $"{Retro}.phone.spec.tsx",
            $"{Points}.ts", $"{Points}.test.ts", $"{UsePoints}.ts", $"{UsePoints}.test.tsx", NoSpec);
    }

    // The Feature Editor plan whose first task owns the files, and that task's title.
    private static (JsonObject Arguments, string Task) PlanOwning(params string?[] files)
    {
        var arguments = PlanFixture.FeatureEditor.Arguments();
        arguments["project"] = "SHIP";
        arguments["repo"] = Repo;
        var task = arguments["stories"]![0]!["tasks"]![0]!.AsObject();
        task["owned_files"] = JsonSerializer.SerializeToNode(files);
        return (arguments, task["title"]!.GetValue<string>());
    }

    private async Task<McpReply> PreviewAsync(JsonObject arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "capture_plan", arguments.ToJsonString());

    private static JsonElement Error(McpReply reply) => reply.Structured().GetProperty("error");

    private static List<JsonElement> PreviewWarnings(McpReply reply)
    {
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return [.. reply.Structured().GetProperty("warnings").EnumerateArray()];
    }

    private static string ShouldBeRefusedOnOwnedFiles(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue(reply.Body);
        Error(reply).GetProperty("code").GetString().ShouldBe("validation");
        Error(reply).GetProperty("field").GetString().ShouldBe("stories[0].tasks[0].owned_files");
        return Error(reply).GetProperty("message").GetString()!;
    }

    private static JsonElement ShouldPreviewWithOneRepoWarning(McpReply reply)
    {
        var warning = PreviewWarnings(reply).ShouldHaveSingleItem();
        warning.GetProperty("field").GetString().ShouldBe("repo");
        return warning;
    }

    [Test]
    public async Task CapturePlan_WhenTaskOwnsComponentWithoutItsSpec_ShouldBeValidationNamingTaskAndSpec()
    {
        var (arguments, task) = PlanOwning($"{Board}.tsx", $"{Board}.phone.spec.tsx");

        var message = ShouldBeRefusedOnOwnedFiles(await PreviewAsync(arguments));

        message.ShouldContain($"Task \"{task}\" owns {Board}.tsx but not {Board}.spec.tsx beside it in acme/storefront on main");
    }

    [Test]
    public async Task CapturePlan_WhenTaskOwnsComponentAndItsSpecs_ShouldPreview()
    {
        var (arguments, _) = PlanOwning($"{Board}.tsx", $"{Board}.spec.tsx", $"{Board}.phone.spec.tsx");

        PreviewWarnings(await PreviewAsync(arguments)).ShouldBeEmpty();
    }

    [Test]
    public async Task CapturePlan_WhenPhoneChangeLeavesOutThePhoneSpec_ShouldBeValidationUntilTheTaskOwnsIt()
    {
        var (without, _) = PlanOwning($"{Retro}.tsx");
        var (with, _) = PlanOwning($"{Retro}.tsx", $"{Retro}.phone.spec.tsx");

        ShouldBeRefusedOnOwnedFiles(await PreviewAsync(without)).ShouldContain($"{Retro}.phone.spec.tsx");
        PreviewWarnings(await PreviewAsync(with)).ShouldBeEmpty();
    }

    [TestCase(Points, ".test.ts")]
    [TestCase(UsePoints, ".test.tsx")]
    public async Task CapturePlan_WhenTaskOwnsHelperWithoutItsVitestTest_ShouldBeValidationNamingIt(string helper, string ending)
    {
        var (arguments, _) = PlanOwning($"{helper}.ts");

        ShouldBeRefusedOnOwnedFiles(await PreviewAsync(arguments)).ShouldContain($"but not {helper}{ending} beside it");
    }

    [Test]
    public async Task CapturePlan_WhenAnotherTaskOwnsTheSpec_ShouldBeValidation()
    {
        var (arguments, _) = PlanOwning($"{Points}.ts");
        arguments["stories"]![1]!["tasks"]![0]!["owned_files"] = new JsonArray($"{Points}.test.ts");

        ShouldBeRefusedOnOwnedFiles(await PreviewAsync(arguments)).ShouldContain($"{Points}.test.ts");
    }

    // A spec alone, a file with no spec, a new file, padding and a repeat.
    [Test]
    public async Task CapturePlan_WhenNoOwnedFileMissesASpec_ShouldPreview()
    {
        var (arguments, _) = PlanOwning($"{Board}.spec.tsx", NoSpec, "web/src/board/New.tsx", $" {Points}.ts ", $"{Points}.test.ts", $"{Points}.ts");

        PreviewWarnings(await PreviewAsync(arguments)).ShouldBeEmpty();
    }

    [TestCase("")]
    [TestCase(null)]
    [TestCase("./web/src/board/NoMatch.tsx")]
    [TestCase("web\\src\\board\\NoMatch.tsx")]
    [TestCase("web/src/board/")]
    [TestCase("web/src/board")]
    [TestCase("web/src/board/*.tsx")]
    [TestCase("web/src/board/BoardPage.{tsx,spec.tsx}")]
    public async Task CapturePlan_WhenAnEntryIsNotOneFile_ShouldBeValidation(string? entry)
    {
        var (arguments, _) = PlanOwning(entry);

        ShouldBeRefusedOnOwnedFiles(await PreviewAsync(arguments)).ShouldContain($"owns \"{entry}\", which is not one file");
    }

    [Test]
    public async Task CapturePlan_WhenTheSharedBranchExists_ShouldCheckTheSpecsThere()
    {
        _codeHost.Put(SharedBranch, NoSpec, "web/src/board/NoMatch.spec.tsx", $"{Points}.ts");
        var (arguments, _) = PlanOwning(NoSpec, $"{Points}.ts");

        var message = ShouldBeRefusedOnOwnedFiles(await PreviewAsync(arguments));

        message.ShouldContain($"web/src/board/NoMatch.spec.tsx beside it in acme/storefront on {SharedBranch}");
        message.ShouldNotContain($"{Points}.test.ts");
    }

    [Test]
    public async Task CapturePlan_WhenManyTasksOwnFiles_ShouldListTheRepositoryOnce()
    {
        var (arguments, _) = PlanOwning(NoSpec, $"{Points}.ts", $"{Points}.test.ts");
        foreach (var task in arguments["stories"]!.AsArray().SelectMany(story => story!["tasks"]!.AsArray()).Skip(1))
        {
            task!["owned_files"] = new JsonArray(NoSpec);
        }

        PreviewWarnings(await PreviewAsync(arguments)).ShouldBeEmpty();

        _codeHost.Reads.ShouldBe([$"head {SharedBranch}", "head main", "tree main"]);
    }

    [Test]
    public async Task CapturePlan_WhenNoTaskListsOwnedFiles_ShouldPreviewWithoutListingTheRepository()
    {
        var (arguments, _) = PlanOwning();

        PreviewWarnings(await PreviewAsync(arguments)).ShouldBeEmpty();

        _codeHost.Reads.ShouldBeEmpty();
    }

    [Test]
    public async Task CapturePlan_WhenOwnedFilesComeWithoutRepo_ShouldBeValidationOnRepo()
    {
        var (arguments, task) = PlanOwning(NoSpec);
        arguments.Remove("repo");

        var reply = await PreviewAsync(arguments);

        reply.IsToolError().ShouldBeTrue();
        Error(reply).GetProperty("field").GetString().ShouldBe("repo");
        Error(reply).GetProperty("message").GetString()!.ShouldContain($"Task \"{task}\" lists owned_files, so pass repo");
    }

    [Test]
    public async Task CapturePlan_WhenTheRepoIsUnreadable_ShouldPreviewWithARepoWarning()
    {
        var (arguments, _) = PlanOwning($"{Board}.tsx");
        arguments["repo"] = $"github.com/{FakeCodeHost.Secret}";

        ShouldPreviewWithOneRepoWarning(await PreviewAsync(arguments)).GetProperty("message").GetString()!.ShouldContain("repo_unreadable");
    }

    [Test]
    public async Task CapturePlan_WhenTheListingFails_ShouldPreviewWithAWarningThatSpecsMayBeMissed()
    {
        _codeHost.TreeStatus = CommitReadStatus.Unreadable;
        var (arguments, _) = PlanOwning($"{Board}.tsx");

        ShouldPreviewWithOneRepoWarning(await PreviewAsync(arguments)).GetProperty("message").GetString()!.ShouldContain("couldn't list every file of acme/storefront on main");
    }

    [Test]
    public async Task CapturePlan_WhenTheListingIsCutShort_ShouldStillRefuseAListedSpec()
    {
        _codeHost.Truncated = true;
        var (unowned, _) = PlanOwning($"{Points}.ts");
        var (owned, _) = PlanOwning(NoSpec);

        ShouldBeRefusedOnOwnedFiles(await PreviewAsync(unowned)).ShouldContain($"{Points}.test.ts");
        ShouldPreviewWithOneRepoWarning(await PreviewAsync(owned)).GetProperty("message").GetString()!.ShouldContain("couldn't list every file");
    }
}
