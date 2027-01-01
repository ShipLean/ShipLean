using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Retros.Insights;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Retros.Insights;

// The estimate of the action items Insights lists, in a project that estimates in tokens (SHIP-3063).
public sealed class RetroInsightsTokenTests : ApiFixture
{
    private IRetroInsightsReader Reader => Host.Services.GetRequiredService<IRetroInsightsReader>();

    [Test]
    public async Task Insights_WhenProjectInTokens_ShouldGiveEachActionItsEstimate()
    {
        await using var connection = await OpenDatabaseAsync();
        var (world, own, sum, none) = await ArrangeAsync(connection, "tokens");

        var result = await Reader.GetAsync(world.Project.Id, RetroRange.Last6, CancellationToken.None);

        var rows = result.ActionItems.ToDictionary(row => row.Action.WorkItemId);
        rows[own].Tokens.ShouldNotBeNull().Own.ShouldBe(600_000);
        rows[sum].Tokens.ShouldNotBeNull().Own.ShouldBeNull();
        rows[sum].Tokens!.ChildSum.ShouldBe(40_000);
        rows[sum].Tokens!.Unestimated.ShouldBe(1);
        rows[none].Tokens.ShouldNotBeNull().ShouldSatisfyAllConditions(
            tokens => tokens.Own.ShouldBeNull(),
            tokens => tokens.ChildSum.ShouldBeNull());
        result.ActionItems.ShouldAllBe(row => row.Action.Points == null);
        result.Themes.Single().ActionItems.ShouldAllBe(action => action.Points == null);
    }

    [Test]
    public async Task Insights_WhenProjectInPoints_ShouldSendNoTokens()
    {
        await using var connection = await OpenDatabaseAsync();
        var (world, own, _, _) = await ArrangeAsync(connection, "points");

        var result = await Reader.GetAsync(world.Project.Id, RetroRange.Last6, CancellationToken.None);

        result.ActionItems.Count.ShouldBe(3);
        result.ActionItems.ShouldAllBe(row => row.Tokens == null);
        result.ActionItems.Single(row => row.Action.WorkItemId == own).Action.Points.ShouldBe(3);
    }

    [TestCase("points")]
    [TestCase("tokens")]
    public async Task Insights_WhenPoolHasOneConnection_ShouldAnswer(string unit)
    {
        await using var connection = await OpenDatabaseAsync();
        var (world, _, _, _) = await ArrangeAsync(connection, unit);
        var settings = new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(ConnectionString)) { MaxPoolSize = 1, Timeout = 2 };
        await using var single = NpgsqlDataSource.Create(settings.ConnectionString);
        var registrations = new ServiceCollection().AddScoped<ITokenEstimates>(_ => new TokenEstimates(single));
        await using var services = (ServiceProvider)new DefaultServiceProviderFactory().CreateServiceProvider(registrations);
        var reader = new RetroInsightsReader(single, TimeProvider.System, Host.Services.GetRequiredService<IRetroCards>(),
            Host.Services.GetRequiredService<IRetroMergeProposals>(), services.GetRequiredService<IServiceScopeFactory>(), Host.Services.GetRequiredService<ISprintsGate>());

        var result = await reader.GetAsync(world.Project.Id, RetroRange.Last6, CancellationToken.None);

        result.ActionItems.Count.ShouldBe(3);
    }

    // Three action items: one with its own estimate (and 3 points), one with tasks under it (one of them not estimated) and one
    // with nothing.
    private static async Task<(RetroInsightsReaderTests.World World, Guid Own, Guid Sum, Guid None)> ArrangeAsync(NpgsqlConnection connection, string unit)
    {
        var project = await ArrangedProject.CreateAsync(connection);
        var sprint = await RetroArrangement.SprintAsync(connection, project.Id, "S1", new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 8));
        var world = new RetroInsightsReaderTests.World(connection, project, [sprint], new RetroSeed(connection, project.Id));
        var theme = await world.Seed.ThemeAsync("Slow reviews");
        var own = await world.ActionAsync(theme, raisedIn: 0);
        var sum = await world.ActionAsync(theme, raisedIn: 0);
        var none = await world.ActionAsync(theme, raisedIn: 0);
        var estimated = await RetroHistory.CreateAsync(connection, new WorkItemBuilder(project.Id).WithType("task").WithTitle("Estimated task").WithParent(sum));
        await RetroHistory.CreateAsync(connection, new WorkItemBuilder(project.Id).WithType("task").WithTitle("Other task").WithParent(sum));
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 3, estimate_tokens = 600000 WHERE id = @own", new { own });
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = 40000 WHERE id = @estimated", new { estimated });
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = project.Id });
        return (world, own, sum, none);
    }
}
