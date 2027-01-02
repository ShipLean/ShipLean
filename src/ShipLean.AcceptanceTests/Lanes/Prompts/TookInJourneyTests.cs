using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Prompts;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.AcceptanceTests.Lanes.Prompts;

// An admin who has already brought a built-in change into their own text by hand, and says so with the editor's tick box.
[TestFixture]
public class TookInJourneyTests : SeededAcceptanceTest
{
    [Test]
    [CancelAfter(240_000)]
    public async Task Admin_WhenSavingTicked_ShouldClearTheUpdate()
    {
        var current = new BuiltInPrompts().Text(PromptKey.Guide).Replace("\r\n", "\n", StringComparison.Ordinal);
        var older = current + "\nA line the built-in has since dropped.\n";
        await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Guide)
            .WithNumber(1).WithText(current + "\nProject rule: squash before merging.\n").WithNote("Project rule")
            .WithBuiltInText(older).WithCreatedAt(TimeProvider.System.GetUtcNow().AddDays(-3)).InUse().InsertAsync(ConnectionString);
        var prompts = new PromptsAdminPage(Page);

        await prompts.OpenAsync("SHIP", "guide");
        await Expect(prompts.DetailChip).ToContainTextAsync("Built-in updated");
        await prompts.OpenEditorAsync();
        await prompts.TookInTick.CheckAsync();
        // Nothing else changes: the tick alone is what gets saved.
        await prompts.SaveWithNoteAsync("Merged by hand");

        await prompts.OpenAsync("SHIP", "guide");
        await Expect(prompts.DetailChip).ToContainTextAsync("Custom v2");
        await Expect(prompts.UpdateBanner).ToBeHiddenAsync();
    }
}
