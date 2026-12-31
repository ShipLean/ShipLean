using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Retros;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Retros.Store;

// The sprint view, Insights and Search all apply the recurring rule through RetroThemeSeries, so one arranged history gives one answer.
// Four weekly sprints that all ended in March 2026 (Monday 2 March is S1).
public sealed class RetroThemeSeriesAgreementTests : ApiFixture
{
    private static readonly Guid Joel = SeedIds.Users.Joel;
    private static readonly DateOnly FirstMonday = new(2026, 3, 2);

    [Test]
    public async Task Recurring_WhenOneHistory_ShouldBeTheSameInSprintInsightsAndSearch()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (Joel, ProjectRole.Member));
        var sprints = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            var start = FirstMonday.AddDays(7 * i);
            sprints.Add(await RetroArrangement.SprintAsync(connection, project.Id, $"S{i + 1}", start, start.AddDays(6)));
        }

        var seed = new RetroSeed(connection, project.Id);
        var stuck = await seed.ThemeAsync("Stuck reviews");
        var fixedTheme = await seed.ThemeAsync("Fixed by an action");
        int[] fixedCounts = [4, 1, 1, 1];
        for (var sprint = 0; sprint < 4; sprint++)
        {
            var retro = await seed.RetroAsync(new RetroSeedRetro(Joel, RetroRole.Person, SprintId: sprints[sprint]));
            var at = Noon(sprint);
            await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, $"Stuck {sprint}", ThemeId: stuck, CreatedAt: at));
            for (var i = 0; i < fixedCounts[sprint]; i++)
            {
                await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, $"Fixed {sprint}-{i}", ThemeId: fixedTheme, CreatedAt: at.AddMinutes(i + 1)));
            }
        }

        // Closed during S1 but never sat in a sprint: its closing sprint is the one whose dates contain the completion date.
        var action = await RetroHistory.CreateAsync(connection, new WorkItemBuilder(project.Id).WithType("action").WithTitle("Fix reviews"));
        await seed.ActionAsync(new RetroSeedAction(action, fixedTheme, RaisedSprintId: sprints[3]));
        await RetroHistory.CompleteAsync(connection, action, Noon(0).AddHours(1));

        using var scope = Host.Services.CreateScope();
        var sprintView = await scope.ServiceProvider.GetRequiredService<ISprintRetroReader>().GetAsync(sprints[3], CancellationToken.None);
        var insights = await scope.ServiceProvider.GetRequiredService<IRetroInsightsReader>().GetAsync(project.Id, RetroRange.All, CancellationToken.None);
        var search = await scope.ServiceProvider.GetRequiredService<IRetroSearchReader>().SearchAsync(project.Id, new RetroSearchQuery(null, null, null, null, null, null, null, null, null, null, null), CancellationToken.None);

        sprintView.Recurring.Select(strip => strip.Theme.Id).ShouldBe([stuck]);
        insights.Themes.Where(row => row.Status == RetroThemeStatus.Recurring).Select(row => row.Theme.Id).ShouldBe([stuck]);
        search.Rows.Where(row => row.Recurring).Select(row => row.Theme!.Id).Distinct().ShouldBe([stuck]);
        insights.Themes.Single(row => row.Theme.Id == fixedTheme).LastVerdict.ShouldBe(RetroVerdict.Helped);
        sprintView.ActionItems.Single(row => row.Action.WorkItemId == action).Impact.ShouldBe(RetroVerdict.Helped);
    }

    // Without sprints Insights and Search both apply the rule to weeks. Points are placed in weeks before this one, so they are in the past.
    // An unthemed point from 9 weeks back starts the series there: the empty weeks lower the average before the fix, which then did not help.
    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task Recurring_WhenSprintsOff_ShouldBeTheSameInInsightsAndSearch(bool hasSprints, bool olderPoint)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (Joel, ProjectRole.Member));
        if (hasSprints)
        {
            await RetroArrangement.SprintAsync(connection, project.Id, "S1", FirstMonday, FirstMonday.AddDays(6));
        }

        var seed = new RetroSeed(connection, project.Id);
        var stuck = await seed.ThemeAsync("Stuck reviews");
        var fixedTheme = await seed.ThemeAsync("Fixed by an action");
        var story = await RetroHistory.CreateAsync(connection, new WorkItemBuilder(project.Id).WithType("story"));
        var retro = await seed.RetroAsync(new RetroSeedRetro(Joel, RetroRole.Person, WorkItemId: story));
        int[] fixedCounts = [4, 1, 1, 1];
        for (var week = 0; week < 4; week++)
        {
            var at = WeeksAgo(4 - week);
            await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, $"Stuck {week}", ThemeId: stuck, CreatedAt: at));
            for (var i = 0; i < fixedCounts[week]; i++)
            {
                await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, $"Fixed {week}-{i}", ThemeId: fixedTheme, CreatedAt: at.AddMinutes(i + 1)));
            }
        }
        if (olderPoint)
        {
            await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, "Long ago", CreatedAt: WeeksAgo(9)));
        }

        var action = await RetroHistory.CreateAsync(connection, new WorkItemBuilder(project.Id).WithType("action").WithTitle("Fix reviews"));
        await seed.ActionAsync(new RetroSeedAction(action, fixedTheme));
        await RetroHistory.CompleteAsync(connection, action, WeeksAgo(4).AddHours(1));
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @id", new { id = project.Id });
        Guid[] expected = olderPoint ? [stuck, fixedTheme] : [stuck];

        using var scope = Host.Services.CreateScope();
        var insights = await scope.ServiceProvider.GetRequiredService<IRetroInsightsReader>().GetAsync(project.Id, RetroRange.Weeks6, CancellationToken.None);
        var reader = scope.ServiceProvider.GetRequiredService<IRetroSearchReader>();
        var all = new RetroSearchQuery(null, null, null, null, null, null, null, null, null, null, null);
        var search = await reader.SearchAsync(project.Id, all, CancellationToken.None);
        var only = await reader.SearchAsync(project.Id, all with { Recurring = true }, CancellationToken.None);

        insights.Themes.Where(row => row.Status == RetroThemeStatus.Recurring).Select(row => row.Theme.Id).ShouldBe(expected, ignoreOrder: true);
        search.Rows.Where(row => row.Recurring).Select(row => row.Theme!.Id).Distinct().ShouldBe(expected, ignoreOrder: true);
        only.Rows.Select(row => row.Id).ShouldBe(search.Rows.Where(row => row.Theme is { } theme && expected.Contains(theme.Id)).Select(row => row.Id));
        only.Rows.ShouldNotBeEmpty();

        // With sprints on the rule runs over sprints again, and none of these points is in one.
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = true WHERE id = @id", new { id = project.Id });
        (await reader.SearchAsync(project.Id, all with { Recurring = true }, CancellationToken.None)).Rows.ShouldBeEmpty();
    }

    private static DateTimeOffset WeeksAgo(int weeks)
    {
        var today = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);
        var day = today.AddDays(-(((int)today.DayOfWeek + 6) % 7) - (7 * weeks));
        return RetroArrangement.Noon(day.Year, day.Month, day.Day);
    }

    private static DateTimeOffset Noon(int sprint)
    {
        var day = FirstMonday.AddDays((7 * sprint) + 2);
        return RetroArrangement.Noon(day.Year, day.Month, day.Day);
    }
}
