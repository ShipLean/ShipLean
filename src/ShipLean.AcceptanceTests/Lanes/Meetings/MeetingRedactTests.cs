using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.AcceptanceTests.Pages.Shell;

namespace ShipLean.AcceptanceTests.Lanes.Meetings;

// Redacting a word from the seeded transcript. Stays red until the real Update lands (SHIP-2349): the stub PATCH
// returns the meeting unchanged.
[TestFixture]
public class MeetingRedactTests : SeededAcceptanceTest
{
    private const string Warning = "This can't be undone. The old text is gone for good.";

    [Test]
    public async Task Redact_WhenAWordIsRemovedAndConfirmed_ShouldShowItAfterReloadWithTheEditedLine()
    {
        var shell = new ShellFrame(Page);
        var edit = new MeetingEditPage(Page);
        await shell.OpenAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));
        await edit.TranscriptToggle.ClickAsync();
        await edit.TranscriptEdit.ClickAsync();
        var text = await edit.TranscriptInput.InputValueAsync();
        await edit.TranscriptInput.FillAsync(text.Replace("sandbox keys", "[redacted]", StringComparison.Ordinal));

        await edit.TranscriptSave.ClickAsync();
        await Expect(edit.WarningText).ToHaveTextAsync(Warning);
        await edit.WarningConfirm.ClickAsync();
        await Expect(edit.WarningConfirm).ToBeHiddenAsync();

        await Page.ReloadAsync();
        await edit.TranscriptToggle.ClickAsync();
        await Expect(edit.TranscriptText).ToContainTextAsync("we only need the [redacted].");
        await Expect(edit.TranscriptEditedLine).ToContainTextAsync("Transcript edited by");
    }
}
