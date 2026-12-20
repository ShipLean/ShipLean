using System.Net;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Rituals;

// Priya is a member of SHIP, not an admin (SHIP-2676 D7). She reads the list, a ritual, its runs and a run that waits for an answer, and
// nothing offers her a change. The mark in the menu is the admins': a failed run she opens stays unseen, so Joel's number stays.
[TestFixture]
public class RitualMemberTests : SeededAcceptanceTest
{
    private const string SeenSql = "SELECT seen_at FROM ritual_run WHERE id = @run";
    private const string SessionStateSql = "SELECT state FROM agent_session WHERE id = @session";
    private const string Question = "Is 3.2 released, or should I compare the docs with 3.1?";

    private static readonly Dictionary<string, string> Client = new() { ["X-ShipLean-Client"] = "ritual-member-journey" };

    private Guid _waitingRitual;
    private Guid _waitingRun;
    private Guid _waitingSession;
    private Guid _failedRitual;
    private Guid _failedRun;

    protected override TestUser SignedInAs => TestUser.Priya;

    [OneTimeSetUp]
    public async Task ArrangeRitualsAsync()
    {
        var agent = await RitualPhonePage.ArrangeAgentAsync(ConnectionString, SeedIds.Projects.Ship);
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        _waitingRitual = await new RitualSeeds(SeedIds.Projects.Ship).WithName("Package audit").InsertAsync(connection);
        (_waitingRun, _waitingSession) = await RitualSeeds.InsertStartedRunAsync(connection, _waitingRitual, agent, "inputRequired");
        await RitualPhonePage.AddActivityAsync(ConnectionString, _waitingSession, "elicitation", Question);
        _failedRitual = await new RitualSeeds(SeedIds.Projects.Ship).WithName("Stale pull requests").InsertAsync(connection);
        _failedRun = await RitualSeeds.InsertRunAsync(connection, _failedRitual, "blocked", "noRepository");
    }

    [Test]
    public async Task MemberReadsRunsAndCannotChangeAnything_WhenNotAnAdmin_ShouldOfferNoChange()
    {
        var rituals = new RitualPhonePage(Page);
        var requests = new List<string>();
        Page.Request += (_, request) => requests.Add($"{request.Method} {new Uri(request.Url).AbsolutePath}");

        // 1. The list: every ritual, no New ritual, and the switch is a word.
        await rituals.OpenAsync(RitualPhonePage.ListPath("SHIP"));
        await Expect(rituals.Row("Package audit")).ToBeVisibleAsync();
        await Expect(rituals.Rows).ToHaveCountAsync(4);
        await Expect(rituals.NewRitual).ToHaveCountAsync(0);
        await Expect(rituals.Row("Package audit").GetByTestId(RitualsTestIds.RitualSwitch)).ToHaveTextAsync("Run Package audit: On");
        await Expect(rituals.Row("Package audit").GetByTestId(RitualsTestIds.RitualSwitch)).Not.ToHaveAttributeAsync("role", "switch");
        await Expect(rituals.MenuMark).ToHaveCountAsync(0);

        // 2. A ritual and its runs: no Run now, no Edit.
        await rituals.RowName("Package audit").ClickAsync();
        await Expect(rituals.PageBody).ToHaveAttributeAsync("data-ritual-id", _waitingRitual.ToString());
        await Expect(rituals.RunRows).ToHaveCountAsync(1);
        await Expect(rituals.Switch).ToHaveTextAsync("Run Package audit: On");
        await Expect(rituals.RunNow).ToHaveCountAsync(0);
        await Expect(rituals.Edit).ToHaveCountAsync(0);

        // 3. A run that waits for an answer: she reads the question and has no box, Send or Stop.
        await rituals.RunDue.ClickAsync();
        await Expect(rituals.Panel).ToHaveAttributeAsync("data-state", "needsInput");
        await Expect(rituals.Question).ToContainTextAsync(Question);
        await Expect(rituals.ReplyText).ToHaveCountAsync(0);
        await Expect(rituals.ReplySend).ToHaveCountAsync(0);
        await Expect(rituals.Stop).ToHaveCountAsync(0);

        // 4. A run that did not start, opened by its address: she reads it, and opening it marks nothing as seen.
        await rituals.OpenAsync(RitualPhonePage.RitualPath("SHIP", _failedRitual, _failedRun));
        await Expect(rituals.Panel).ToHaveAttributeAsync("data-state", "blocked");
        await Expect(rituals.Panel).ToHaveAttributeAsync("data-run-id", _failedRun.ToString());
        await Expect(rituals.RunNow).ToHaveCountAsync(0);
        requests.Where(r => r.EndsWith("/seen", StringComparison.Ordinal)).ShouldBeEmpty();
        (await RitualPhonePage.ScalarAsync<DateTimeOffset?>(ConnectionString, SeenSql, ("run", _failedRun))).ShouldBeNull();

        // 5. The form's address, opened directly: only admins, and no form.
        await rituals.OpenAsync(RitualPhonePage.NewPath("SHIP"));
        await Expect(rituals.FormError).ToHaveTextAsync("Only project admins can change rituals.");
        await Expect(rituals.FormName).ToHaveCountAsync(0);
        await Expect(rituals.FormSave).ToHaveCountAsync(0);
        await rituals.OpenAsync(RitualPhonePage.EditPath("SHIP", _waitingRitual));
        await Expect(rituals.FormError).ToHaveTextAsync("Only project admins can change rituals.");
        await Expect(rituals.FormName).ToHaveCountAsync(0);

        // 6. The server says the same to a request she makes without the screen, and the waiting run is as it was.
        var answer = await Page.Context.APIRequest.PostAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/rituals/{_waitingRitual}/runs/{_waitingRun}/reply",
            new APIRequestContextOptions { DataObject = new { text = "3.2 is out." }, Headers = Client });
        var runNow = await Page.Context.APIRequest.PostAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/rituals/{_waitingRitual}/run-now", new APIRequestContextOptions { Headers = Client });
        ((HttpStatusCode)answer.Status, (HttpStatusCode)runNow.Status).ShouldBe((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden));
        (await RitualPhonePage.ScalarAsync<string>(ConnectionString, SessionStateSql, ("session", _waitingSession))).ShouldBe("inputRequired");

        // 7. Joel's number in the menu is still two: the run that waits and the ritual with a blocked run nobody opened.
        await SignOutAsync();
        await SignInAsync(TestUser.Joel.Email!, TestUser.Joel.Password!);
        await rituals.OpenAsync(RitualPhonePage.ListPath("SHIP"));
        await Expect(rituals.MenuMark).ToHaveTextAsync("2");
    }
}
