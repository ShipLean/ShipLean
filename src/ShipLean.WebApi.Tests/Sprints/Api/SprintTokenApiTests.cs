using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Sprints;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Sprints.Api;

// Sprints of a project that estimates in tokens (SHIP-177 contract C6): a total instead of capacity, velocity and burndown.
// SHIP is switched to tokens before each test; its seeded history and capacity stay stored underneath.
[TestFixture]
public class SprintTokenApiTests : ApiFixture
{
    private const string NoCapacity = "This project estimates in tokens, so sprints have no capacity.";

    private static DateOnly Today => DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);

    [SetUp]
    public async Task UseTokensAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectEstimates.UseTokensAsync(connection, SeedIds.Projects.Ship);
    }

    [Test]
    public async Task Metrics_WhenProjectInTokens_ShouldTotalAndLeaveTheBurndownEmpty()
    {
        await using var connection = await OpenDatabaseAsync();
        var sprint = await ArrangeSprintAsync(connection, "Token metrics", Today.AddDays(-600), Today.AddDays(-587));
        await ItemAsync(connection, "story", sprint, 100_000, points: 5);
        var bug = await ItemAsync(connection, "bug", sprint, null);
        await ItemAsync(connection, "task", null, 20_000, bug, "Closed");
        await ItemAsync(connection, "task", null, null, bug);
        await ItemAsync(connection, "action", sprint, null);
        await ItemAsync(connection, "story", sprint, 999_000, state: "Removed");

        var metrics = await Api.GetAsync<SprintMetricsDto>($"api/sprints/{sprint}/metrics");

        metrics.Tokens.ShouldBe(new TokenTotalDto(120_000, 100_000, 2));
        (metrics.Committed, metrics.Completed, metrics.Remaining).ShouldBe((0m, 0m, 0m));
        metrics.Burndown.ShouldBeEmpty();
        metrics.WorkingDays.ShouldNotBeEmpty();
    }

    [Test]
    public async Task Metrics_WhenStoryAndItsTasksAreInTheSprint_ShouldCountThemOnce()
    {
        await using var connection = await OpenDatabaseAsync();
        var sprint = await ArrangeSprintAsync(connection, "Token once", Today.AddDays(-560), Today.AddDays(-547));
        var summed = await ItemAsync(connection, "story", sprint, null);
        await ItemAsync(connection, "task", sprint, 30_000, summed);
        await ItemAsync(connection, "task", sprint, 40_000, summed);
        var own = await ItemAsync(connection, "story", sprint, 100_000);
        await ItemAsync(connection, "task", sprint, 50_000, own);

        var metrics = await Api.GetAsync<SprintMetricsDto>($"api/sprints/{sprint}/metrics");

        metrics.Tokens.ShouldBe(new TokenTotalDto(170_000, 170_000, 0));
    }

    [Test]
    public async Task Velocity_WhenProjectInTokens_ShouldBeEmpty()
    {
        var velocity = await Api.GetAsync<VelocityDto>($"api/projects/{SeedIds.Projects.Ship}/velocity");

        velocity.Sprints.ShouldBeEmpty();
        (velocity.Average, velocity.Override).ShouldBe((0m, (decimal?)null));
    }

    [Test]
    public async Task Forecast_WhenProjectInTokens_ShouldBeEmpty()
    {
        var forecast = await Api.GetAsync<ForecastDto>($"api/projects/{SeedIds.Projects.Ship}/forecast");

        forecast.Sprints.ShouldBeEmpty();
    }

    [Test]
    public async Task Capacity_WhenProjectInTokens_ShouldBeEmpty()
    {
        await using var connection = await OpenDatabaseAsync();
        var sprint = await ArrangeCapacityAsync(connection, "Token capacity", Today.AddDays(400));

        var capacity = await Api.GetAsync<SprintCapacityDto>($"api/sprints/{sprint}/capacity");

        capacity.Members.ShouldBeEmpty();
        (capacity.TeamTotal, capacity.Velocity, capacity.VelocityDefault).ShouldBe((0m, (decimal?)null, 0m));
        capacity.WorkingDays.ShouldBe(10);
    }

    [Test]
    public async Task PutCapacity_WhenProjectInTokens_ShouldRefuse()
    {
        await using var connection = await OpenDatabaseAsync();
        var sprint = await ArrangeCapacityAsync(connection, "Token put", Today.AddDays(430));

        using var response = await Api.PutJsonAsync($"api/sprints/{sprint}/capacity", new SprintCapacityPut([], 30));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain(ApiErrorCodes.Validation);
        body.ShouldContain(NoCapacity);
        (await StoredAsync(connection, sprint)).ShouldBe([99m]);
    }

    [Test]
    public async Task Rollover_WhenProjectInTokens_ShouldCarryTokens()
    {
        await using var connection = await OpenDatabaseAsync();
        var ended = await ArrangeSprintAsync(connection, "Token ended", Today.AddDays(-400), Today.AddDays(-387));
        var next = await ArrangeSprintAsync(connection, "Token next", Today.AddDays(-386), Today.AddDays(-373));
        await connection.ExecuteAsync(
            "INSERT INTO sprint_capacity (id, sprint_id, user_id, capacity_points) VALUES (@id, @next, @user, 8)", new { id = Guid.NewGuid(), next, user = SeedIds.Users.Priya });
        var sized = await ItemAsync(connection, "story", ended, 60_000, points: 3);
        var unsized = await ItemAsync(connection, "bug", ended, null, points: 2);
        await ItemAsync(connection, "story", next, 10_000, points: 8);
        await ItemAsync(connection, "story", next, 5_000, state: "Closed");

        var rollover = await Api.GetAsync<RolloverDto>($"api/sprints/{ended}/rollover");

        rollover.Items.Select(i => (i.WorkItemId, i.Points, i.Tokens!.Own)).ShouldBe([(sized, null, 60_000L), (unsized, null, null)], ignoreOrder: true);
        rollover.NextSprintTokens.ShouldBe(new TokenTotalDto(15_000, 10_000, 0));
        (rollover.NextSprintCapacity, rollover.NextSprintPoints).ShouldBe(((decimal?)null, 0m));
    }

    [Test]
    public async Task SwitchBack_WhenPointsReturn_ShouldShowTheOldCapacityAndVelocity()
    {
        await using var connection = await OpenDatabaseAsync();
        var sprint = await ArrangeCapacityAsync(connection, "Token switch", Today.AddDays(460));
        // The stored 99 isn't what the maths gives, so a recompute that ran would change it.
        using (var scope = Host.Services.CreateScope())
        {
            var changed = await scope.ServiceProvider.GetRequiredService<ISprintCapacityRecompute>().RecomputeAsync(SeedIds.Projects.Ship, null);
            changed.ShouldBeEmpty();
        }

        await connection.ExecuteAsync("UPDATE project SET estimate_unit = 'points' WHERE id = @id", new { id = SeedIds.Projects.Ship });
        var capacity = await Api.GetAsync<SprintCapacityDto>($"api/sprints/{sprint}/capacity");
        var velocity = await Api.GetAsync<VelocityDto>($"api/projects/{SeedIds.Projects.Ship}/velocity");

        (capacity.TeamTotal, capacity.Velocity).ShouldBe((99m, (decimal?)20m));
        velocity.Sprints.ShouldNotBeEmpty();
        velocity.Average.ShouldBeGreaterThan(0m);
    }

    // Closing the running sprint ends it today, which recomputes the capacity of every sprint still open.
    [Test]
    public async Task Rollover_WhenProjectInTokensAndSprintEndsToday_ShouldLeaveTheStoredCapacity()
    {
        await using var connection = await OpenDatabaseAsync();
        var later = await ArrangeCapacityAsync(connection, "Token later", Today.AddDays(490));
        var running = await connection.QuerySingleAsync<Guid>(
            "SELECT id FROM sprint WHERE project_id = @project AND archived_at IS NULL AND start_date <= @today AND end_date > @today ORDER BY start_date LIMIT 1",
            new { project = SeedIds.Projects.Ship, today = Today });

        using var response = await Api.PostJsonAsync($"api/sprints/{running}/rollover", new RolloverRequest([], EndToday: true));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await StoredAsync(connection, later)).ShouldBe([99m]);
    }

    private static async Task<Guid> ArrangeSprintAsync(NpgsqlConnection connection, string name, DateOnly start, DateOnly end)
    {
        var id = Guid.NewGuid();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @project, @name, @start, @end)",
            new { id, project = SeedIds.Projects.Ship, name, start, end });
        return id;
    }

    // A two-week sprint from a Monday, with a velocity of 20 and one member's row.
    private static async Task<Guid> ArrangeCapacityAsync(NpgsqlConnection connection, string name, DateOnly from)
    {
        var start = from.AddDays((8 - (int)from.DayOfWeek) % 7);
        var sprint = await ArrangeSprintAsync(connection, name, start, start.AddDays(13));
        await connection.ExecuteAsync("UPDATE sprint SET capacity_velocity = 20 WHERE id = @sprint", new { sprint });
        await connection.ExecuteAsync(
            "INSERT INTO sprint_capacity (id, sprint_id, user_id, capacity_points) VALUES (@id, @sprint, @user, 99)", new { id = Guid.NewGuid(), sprint, user = SeedIds.Users.Priya });
        return sprint;
    }

    private static async Task<decimal[]> StoredAsync(NpgsqlConnection connection, Guid sprint)
        => [.. await connection.QueryAsync<decimal>("SELECT capacity_points FROM sprint_capacity WHERE sprint_id = @sprint AND archived_at IS NULL", new { sprint })];

    private static async Task<Guid> ItemAsync(
        NpgsqlConnection connection, string type, Guid? sprint, long? tokens, Guid? parent = null, string? state = null, decimal? points = null)
    {
        var builder = new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type).WithTitle($"Token {type}");
        builder = sprint is { } inSprint ? builder.WithSprint(inSprint) : builder;
        builder = parent is { } above ? builder.WithParent(above) : builder;
        builder = state is null ? builder : builder.WithStateNamed(state);
        builder = points is { } value ? builder.WithPoints(value) : builder;
        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @tokens WHERE id = @id", new { id, tokens });
        return id;
    }
}
