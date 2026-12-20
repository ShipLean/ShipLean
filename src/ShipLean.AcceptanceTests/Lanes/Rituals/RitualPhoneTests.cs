using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Rituals;

// Joel, an admin, on a phone (390x844). The route sweep sees a page at rest; this journey measures the controls the sweep can't see, with
// the check the sweep uses (TouchRules): the open run with its question, reply box, Send and Stop, the Stop dialog, and the form with
// each kind of schedule. Then the answer goes through the screen.
[TestFixture]
public class RitualPhoneTests : SeededAcceptanceTest
{
    private const string Question = "Is 3.2 released, or should I compare the docs with 3.1?";
    private const string Answer = "3.2 is out. Compare with that.";
    private const string PromptCountSql = "SELECT count(*) FROM agent_activity WHERE session_id = @session AND type = 'prompt' AND body = @body";

    private Guid _ritual;
    private Guid _run;
    private Guid _session;

    protected override AcceptanceViewport Viewport => AcceptanceViewport.Phone;

    [OneTimeSetUp]
    public async Task ArrangeAWaitingRunAsync()
    {
        var agent = await RitualPhonePage.ArrangeAgentAsync(ConnectionString, SeedIds.Projects.Ship);
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        _ritual = await new RitualSeeds(SeedIds.Projects.Ship).WithName("Package audit").InsertAsync(connection);
        (_run, _session) = await RitualSeeds.InsertStartedRunAsync(connection, _ritual, agent, "inputRequired");
        await RitualPhonePage.AddActivityAsync(ConnectionString, _session, "elicitation", Question);
    }

    [Test]
    public async Task AdminOnAPhoneOpensAWaitingRunAndAnswersIt_WhenOnA390PxScreen_ShouldPassTheTouchRules()
    {
        var rituals = new RitualPhonePage(Page);

        // 1. The list, at rest, then the ritual by tapping its name.
        await rituals.OpenAsync(RitualPhonePage.ListPath("SHIP"));
        await Expect(rituals.Row("Package audit")).ToBeVisibleAsync();
        (await rituals.ViolationsAsync()).ShouldBeEmpty();
        await rituals.RowName("Package audit").TapAsync();
        await Expect(rituals.PageBody).ToHaveAttributeAsync("data-ritual-id", _ritual.ToString());

        // 2. The run opens with a tap on its row's button. Every control of the open run is on screen and passes the rules.
        await rituals.RunDue.TapAsync();
        await Expect(rituals.Panel).ToHaveAttributeAsync("data-run-id", _run.ToString());
        await Expect(rituals.Panel).ToHaveAttributeAsync("data-state", "needsInput");
        await Expect(rituals.Question).ToContainTextAsync(Question);
        await Expect(rituals.Switch).ToBeVisibleAsync();
        await Expect(rituals.RunNow).ToBeVisibleAsync();
        await Expect(rituals.Edit).ToBeVisibleAsync();
        await Expect(rituals.RunDue).ToBeVisibleAsync();
        await Expect(rituals.ReplyText).ToBeVisibleAsync();
        await Expect(rituals.ReplySend).ToBeVisibleAsync();
        await Expect(rituals.Stop).ToBeVisibleAsync();
        (await rituals.ViolationsAsync()).ShouldBeEmpty();

        // 3. The Stop dialog: its controls pass too. It is closed without stopping.
        await rituals.Stop.TapAsync();
        await Expect(rituals.StopConfirm).ToBeVisibleAsync();
        (await rituals.ViolationsAsync()).ShouldBeEmpty();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(rituals.StopConfirm).ToHaveCountAsync(0);

        // 4. The answer goes through the screen: typed in the box, sent with a tap. The box gives way to "answered", and the agent has it.
        await rituals.ReplyText.FillAsync(Answer);
        var reply = await Page.RunAndWaitForApiAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/rituals/{_ritual}/runs/{_run}/reply", "POST", () => rituals.ReplySend.TapAsync());
        reply.Status.ShouldBe(204);
        await Expect(rituals.Answered).ToBeVisibleAsync();
        await Expect(rituals.ReplyText).ToHaveCountAsync(0);
        (await RitualPhonePage.ScalarAsync<long>(ConnectionString, PromptCountSql, ("session", _session), ("body", Answer))).ShouldBe(1);
        (await rituals.ViolationsAsync()).ShouldBeEmpty();

        // 5. The form, one kind of schedule after another: the kinds, the time, the day buttons, the monthly day, the hours and the cron.
        await rituals.OpenAsync(RitualPhonePage.NewPath("SHIP"));
        await Expect(rituals.FormName).ToBeVisibleAsync();
        await Expect(rituals.Kind).ToBeVisibleAsync();
        await Expect(rituals.Time).ToBeVisibleAsync();
        await Expect(rituals.FormSave).ToBeVisibleAsync();
        (await rituals.ViolationsAsync()).ShouldBeEmpty();
        await rituals.Kind.SelectOptionAsync("daysOfWeek");
        await Expect(rituals.Days).ToHaveCountAsync(7);
        await Expect(rituals.Days.Last).ToBeVisibleAsync();
        (await rituals.ViolationsAsync()).ShouldBeEmpty();
        await rituals.Kind.SelectOptionAsync("monthly");
        await Expect(rituals.DayOfMonth).ToBeVisibleAsync();
        (await rituals.ViolationsAsync()).ShouldBeEmpty();
        await rituals.Kind.SelectOptionAsync("everyHours");
        await Expect(rituals.EveryHours).ToBeVisibleAsync();
        (await rituals.ViolationsAsync()).ShouldBeEmpty();
        await rituals.Kind.SelectOptionAsync("custom");
        await Expect(rituals.Cron).ToBeVisibleAsync();
        (await rituals.ViolationsAsync()).ShouldBeEmpty();
    }
}
