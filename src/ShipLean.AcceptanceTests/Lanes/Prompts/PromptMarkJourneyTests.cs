using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Prompts;
using ShipLean.AcceptanceTests.Pages.Shell;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.AcceptanceTests.Lanes.Prompts;

// The count on Ways of working in the side menu. It is the project's, so this class has its own database.
[TestFixture]
public class PromptMarkJourneyTests : SeededAcceptanceTest
{
    private const string Project = "SHIP";

    [Test]
    [CancelAfter(240_000)]
    public async Task Admin_WhenKeepingMine_ShouldSeeTheDotGoWithoutAReload()
    {
        var current = new BuiltInPrompts().Text(PromptKey.Report).Replace("\r\n", "\n", StringComparison.Ordinal);
        await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Report)
            .WithNumber(1).WithText(current + "\nProject rule.\n").WithNote("Project rule")
            .WithBuiltInText("An older built-in.\n" + current).WithCreatedAt(TimeProvider.System.GetUtcNow().AddDays(-3)).InUse()
            .InsertAsync(ConnectionString);
        var prompts = new PromptsAdminPage(Page);
        var shell = new ShellFrame(Page);
        await prompts.OpenAsync(Project, "report");
        await Expect(shell.WaysOfWorkingMark).ToHaveTextAsync("1");
        await Page.EvaluateAsync("() => { window.notReloaded = true; }");

        await prompts.UpdateReview.ClickAsync();
        await prompts.UpdateKeep.ClickAsync();

        await Expect(shell.WaysOfWorkingMark).ToHaveCountAsync(0);
        (await Page.EvaluateAsync<bool>("() => window.notReloaded === true")).ShouldBeTrue();
    }
}
