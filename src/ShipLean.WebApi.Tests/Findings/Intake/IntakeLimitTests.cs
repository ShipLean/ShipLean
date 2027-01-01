using Dapper;
using Npgsql;
using ShipLean.Contracts.Findings;

namespace ShipLean.WebApi.Tests.Findings.Intake;

// The limits of K2: what a project keeps for good, alone and when two batches arrive at once, and what it takes a minute.
[TestFixture]
public class IntakeLimitTests : IntakeFixture
{
    private async Task SeedNamesAsync(Guid projectId, int count, string source = "web")
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO finding_name (project_id, source, name, first_at) SELECT @projectId, @source, 'seeded' || i, now() FROM generate_series(1, @count) i",
            new { projectId, source, count });
    }

    private async Task<IReadOnlyList<string>> StoredNamesAsync(Guid projectId)
    {
        await using var connection = await OpenDatabaseAsync();
        return [.. await connection.QueryAsync<string>("SELECT name FROM finding WHERE project_id = @projectId ORDER BY id", new { projectId })];
    }

    // Holds every insert of a new name back until released, after the intake has counted the ones there are.
    private async Task<(NpgsqlConnection Connection, NpgsqlTransaction Transaction)> HoldNewNamesAsync()
    {
        var connection = await OpenDatabaseAsync();
        var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync("LOCK TABLE finding_name IN SHARE MODE", transaction: transaction);
        return (connection, transaction);
    }

    // Both batches have read the project's names and neither has committed, when they are let go.
    private async Task RaceAsync(FindingsBatchDto first, FindingsBatchDto second)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var (connection, transaction) = await HoldNewNamesAsync();
        await using var held = connection;
        var one = StoreAsync(first, cancellationToken: deadline.Token);
        var two = StoreAsync(second, cancellationToken: deadline.Token);
        await WaitForBlockedAsync(2, deadline.Token);

        await transaction.CommitAsync();

        (await Task.WhenAll(one, two)).ShouldAllBe(result => result == FindingsIntakeResult.Stored);
    }

    [Test]
    public async Task Intake_WhenTheProjectHas500Names_ShouldLeaveOutOnlyTheNewOnes()
    {
        var (project, app) = await ArrangeAsync();
        await SeedNamesAsync(project, 499);

        var result = await StoreAsync(Web(app, Event("seeded1"), Event("fits"), Event("too.many"), Event("seeded2"), Event("fits")));

        result.ShouldBe(FindingsIntakeResult.Stored);
        (await StoredNamesAsync(project)).ShouldBe(["seeded1", "fits", "seeded2", "fits"]);
        (await CountAsync("finding_name", project)).ShouldBe(500);
    }

    [Test]
    public async Task Intake_WhenOneSourceHas500Names_ShouldStillTakeTheOthersNames()
    {
        var (project, app) = await ArrangeAsync();
        await SeedNamesAsync(project, 500);

        await StoreAsync(Mcp(app, Event("create_note", "notes.example.com")));

        (await StoredNamesAsync(project)).ShouldBe(["create_note"]);
    }

    [Test]
    public async Task Intake_WhenTheProjectHas1000Installations_ShouldLeaveOutTheEventAndItsName()
    {
        var (project, app) = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO finding_installation (project_id, installation, first_at) SELECT @project, 'host' || i, now() FROM generate_series(1, 999) i",
            new { project });

        await StoreAsync(Mcp(app, Event("first", "new.example.com"), Event("left.out", "other.example.com"), Event("known", "host1")));

        (await StoredNamesAsync(project)).ShouldBe(["first", "known"]);
        (await CountAsync("finding_installation", project)).ShouldBe(1000);
        (await CountAsync("finding_name", project)).ShouldBe(2);
    }

    [Test]
    public async Task Intake_WhenTwoBatchesAddTheSameNewName_ShouldStoreBoth()
    {
        var (project, app) = await ArrangeAsync();

        await RaceAsync(Web(app, Event("same")), Web(app, Event("same")));

        (await StoredNamesAsync(project)).ShouldBe(["same", "same"]);
        (await CountAsync("finding_name", project)).ShouldBe(1);
        (await CountAsync("finding_installation", project)).ShouldBe(1);
    }

    [Test]
    public async Task Intake_WhenTwoBatchesRaceForTheLastName_ShouldKeepTheLimit()
    {
        var (project, app) = await ArrangeAsync();
        await SeedNamesAsync(project, 499);
        // The installation is there already, so that the two batches meet only at the limit.
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO finding_installation (project_id, installation, first_at) VALUES (@project, 'notes.example.com', now())", new { project });

        await RaceAsync(Web(app, Event("one")), Web(app, Event("two")));

        (await CountAsync("finding_name", project)).ShouldBe(500);
        (await CountAsync("finding", project)).ShouldBe(1);
    }

    [Test]
    public async Task Intake_WhenABatchHasNothingNew_ShouldNotWaitForOneThatHas()
    {
        var (project, app) = await ArrangeAsync();
        await StoreAsync(Web(app, Event("known")));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var (connection, transaction) = await HoldNewNamesAsync();
        await using var held = connection;
        var adding = StoreAsync(Web(app, Event("new")), cancellationToken: deadline.Token);
        await WaitForBlockedAsync(1, deadline.Token);

        var result = await StoreAsync(Web(app, Event("known")), cancellationToken: deadline.Token);

        result.ShouldBe(FindingsIntakeResult.Stored);
        adding.IsCompleted.ShouldBeFalse();
        await transaction.CommitAsync();
        (await adding).ShouldBe(FindingsIntakeResult.Stored);
        (await CountAsync("finding", project)).ShouldBe(3);
    }

    [Test]
    public async Task Intake_WhenAProjectGetsOver1000EventsAMinute_ShouldAnswerTooMany()
    {
        var (project, app) = await ArrangeAsync();
        var (other, otherApp) = await ArrangeAsync();
        FindingsBatchDto Of(int count) => Web(app, [.. Enumerable.Repeat(Event(), count)]);
        for (var i = 0; i < 9; i++)
        {
            (await StoreAsync(Of(100))).ShouldBe(FindingsIntakeResult.Stored);
        }

        (await StoreAsync(Of(50))).ShouldBe(FindingsIntakeResult.Stored);
        (await StoreAsync(Of(51))).ShouldBe(FindingsIntakeResult.TooMany);
        (await StoreAsync(Of(50))).ShouldBe(FindingsIntakeResult.Stored);
        (await StoreAsync(Of(1))).ShouldBe(FindingsIntakeResult.TooMany);
        (await StoreAsync(Web(otherApp, Event()))).ShouldBe(FindingsIntakeResult.Stored);
        (await CountAsync("finding", project)).ShouldBe(1000);
        (await CountAsync("finding", other)).ShouldBe(1);

        Clock.Advance(TimeSpan.FromSeconds(59));
        (await StoreAsync(Of(1))).ShouldBe(FindingsIntakeResult.TooMany);
        Clock.Advance(TimeSpan.FromSeconds(1));
        (await StoreAsync(Of(100))).ShouldBe(FindingsIntakeResult.Stored);
    }

    [Test]
    public async Task Intake_When4AreBeingStoredAnd100Wait_ShouldAnswerTooManyToTheNext()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var connection = await OpenDatabaseAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync("LOCK TABLE project IN ACCESS EXCLUSIVE MODE", transaction: transaction);
        var taken = Enumerable.Range(0, 104).Select(_ => StoreAsync(Web("no such app", Event()), cancellationToken: deadline.Token)).ToList();
        await WaitForBlockedAsync(4, deadline.Token);

        var next = await StoreAsync(Web("no such app", Event()), cancellationToken: deadline.Token);

        next.ShouldBe(FindingsIntakeResult.TooMany);
        await transaction.CommitAsync();
        (await Task.WhenAll(taken)).ShouldAllBe(result => result == FindingsIntakeResult.UnknownApp);
    }
}
