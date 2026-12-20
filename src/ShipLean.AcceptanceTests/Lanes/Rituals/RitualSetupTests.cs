using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Realtime;
using ShipLean.AcceptanceTests.Pages.Rituals;
using ShipLean.AcceptanceTests.Pages.Settings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Rituals;

// Joel, the admin of Storefront (SHIP), sets rituals up on the real app. SHIP has Rituals on and two rituals in the seed but no agent connection,
// so each test first gives the project one with the builders. The hosted scheduler is off in the test host, so nothing runs.
[TestFixture]
public class RitualSetupTests : SeededAcceptanceTest
{
    private const string SeededRitual = "Nightly dependency check";
    private const string UtcCron = "0 19 * * 0-4";
    private const string WeekdayWords = "Weekdays at 02:00";
    private const string BangkokZone = "Bangkok";

    [Test]
    public async Task AdminTurnsRitualsOnAndSeesTheMenu_WhenRitualsIsOff_ShouldShowTheMenuItemAndTheList()
    {
        await ArrangeConnectionAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            await ProjectRituals.SetEnabledAsync(connection, SeedIds.Projects.Ship, false);
        }
        var settings = new SettingsDraftPage(Page);
        var rituals = new RitualsListPage(Page);
        var enabled = Page.GetByTestId(RitualsTestIds.SettingsEnabled);

        await settings.OpenAsync("rituals");
        await Expect(Page.GetByTestId(RitualsTestIds.SettingsPanel)).ToBeVisibleAsync();
        await Expect(enabled).Not.ToBeCheckedAsync();
        await Expect(rituals.MenuItem).ToHaveCountAsync(0);

        await enabled.CheckAsync();
        (await settings.SaveAsync()).Ok.ShouldBeTrue();

        await Expect(rituals.MenuItem).ToBeVisibleAsync();
        await rituals.MenuItem.ClickAsync();
        await Expect(rituals.RowOf(SeededRitual)).ToBeVisibleAsync();
    }

    [Test]
    public async Task AdminWritesARitualAndSeesItsNextRuns_WhenSaved_ShouldPreviewFiveRunsAndListIt()
    {
        await ArrangeConnectionAsync();
        await SetZoneAsync("Asia/Bangkok");
        var name = $"Weekday stale check {Guid.NewGuid():N}";
        var form = new RitualFormPage(Page);
        var rituals = new RitualsListPage(Page);

        // Monday to Friday at 02:00 in Bangkok (UTC+7) is Sunday to Thursday at 19:00 UTC: the day shifts back.
        await rituals.OpenAsync("SHIP");
        await rituals.NewRitual.ClickAsync();
        await Expect(form.Name).ToBeVisibleAsync();
        await form.FillAsync(name, "List the pull requests nobody has touched for a month.");
        await form.PickDaysOfWeekAsync(["Tue", "Wed", "Thu", "Fri"], "02:00");

        await Expect(form.PreviewText).ToHaveTextAsync(WeekdayWords);
        await Expect(form.PreviewCron).ToHaveTextAsync($"Saved as {UtcCron} UTC");
        await Expect(form.PreviewNextRuns).ToHaveCountAsync(5);
        await Expect(form.PreviewNextRuns.First).ToContainTextAsync("02:00");
        await Expect(form.PreviewNextRuns.First).ToContainTextAsync("19:00 UTC");

        (await form.SaveAsync()).Ok.ShouldBeTrue();
        await Expect(Page.GetByTestId(RitualsTestIds.RitualPage)).ToBeVisibleAsync();
        var schedule = Page.GetByTestId(RitualsTestIds.RailSchedule);
        await Expect(schedule).ToContainTextAsync(WeekdayWords);
        await Expect(schedule).ToContainTextAsync(BangkokZone);
        await Expect(schedule).ToContainTextAsync($"Saved as {UtcCron} UTC");

        await rituals.OpenAsync("SHIP");
        var row = rituals.RowOf(name);
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.GetByTestId(RitualsTestIds.RowSchedule)).ToHaveTextAsync(WeekdayWords);
        await Expect(row.GetByTestId(RitualsTestIds.RowNext)).ToContainTextAsync("02:00");
        await Expect(row.GetByTestId(RitualsTestIds.RowNextUtc)).ToContainTextAsync("19:00 UTC");

        // The way back from UTC gives what was picked.
        await row.GetByTestId(RitualsTestIds.RowName).ClickAsync();
        await Page.GetByTestId(RitualsTestIds.Edit).ClickAsync();
        await form.ExpectPickedAsync("daysOfWeek", "02:00", ["Mon", "Tue", "Wed", "Thu", "Fri"], ["Sat", "Sun"]);
    }

    [Test]
    public async Task AdminPicksACronThatRunsTooOftenAndCannotSave_WhenCronIsEveryFiveMinutes_ShouldShowTheServersMessageAndSaveNothing()
    {
        await ArrangeConnectionAsync();
        var name = $"Too often {Guid.NewGuid():N}";
        var form = new RitualFormPage(Page);
        var rituals = new RitualsListPage(Page);

        await form.OpenNewAsync("SHIP");
        await form.FillAsync(name, "Say hello.");
        await form.UseCustomCronAsync("*/5 * * * *");

        await Expect(form.ScheduleError).ToHaveTextAsync("Runs must be at least 1 hour apart.");
        await Expect(form.SaveButton).ToBeDisabledAsync();
        await Expect(form.PreviewNextRuns).ToHaveCountAsync(0);

        await rituals.OpenAsync("SHIP");
        await Expect(rituals.RowOf(SeededRitual)).ToBeVisibleAsync();
        await Expect(rituals.RowOf(name)).ToHaveCountAsync(0);
    }

    [Test]
    public async Task RitualSavedInAnotherTabAppearsWithoutAReload_WhenAnotherTabSaves_ShouldShowTheRowOnTheOpenList()
    {
        await ArrangeConnectionAsync();
        var name = $"Saved elsewhere {Guid.NewGuid():N}";
        var rituals = new RitualsListPage(Page);
        await rituals.OpenAsync("SHIP");
        await new LiveStatus(Page).WaitUntilLiveAsync();
        await Expect(rituals.RowOf(name)).ToHaveCountAsync(0);

        var other = await Page.Context.NewPageAsync();
        try
        {
            var form = new RitualFormPage(other);
            await form.OpenNewAsync("SHIP");
            await form.FillAsync(name, "Say hello.");
            await form.UseCustomCronAsync("0 5 * * *");
            await Expect(form.PreviewNextRuns).ToHaveCountAsync(5);
            (await form.SaveAsync()).Ok.ShouldBeTrue();
            await Expect(other.GetByTestId(RitualsTestIds.RitualPage)).ToBeVisibleAsync();
        }
        finally
        {
            await other.CloseAsync();
        }

        await Expect(rituals.RowOf(name)).ToHaveCountAsync(1);
    }

    // Gives SHIP a live agent connection when it has none; the seed has none.
    private async Task ArrangeConnectionAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var connectionId = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await using var command = new NpgsqlCommand(
            "UPDATE project SET agent_connection_id = COALESCE(agent_connection_id, @connectionId) WHERE id = @projectId", connection);
        command.Parameters.AddWithValue("connectionId", connectionId);
        command.Parameters.AddWithValue("projectId", SeedIds.Projects.Ship);
        await command.ExecuteNonQueryAsync();
    }

    // The seed does not say which zone the admin is in, so the journey sets one that is not UTC.
    private async Task SetZoneAsync(string zone)
    {
        await using var connection = await OpenDatabaseAsync();
        await using var command = new NpgsqlCommand("UPDATE app_user SET time_zone = @zone WHERE id = @userId", connection);
        command.Parameters.AddWithValue("zone", zone);
        command.Parameters.AddWithValue("userId", SeedIds.Users.Joel);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<NpgsqlConnection> OpenDatabaseAsync()
    {
        var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        return connection;
    }
}
