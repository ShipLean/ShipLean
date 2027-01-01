using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.Findings.Retention;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Backups.Schedule;

namespace ShipLean.WebApi.Tests.Findings.Retention;

// The retention pass over the real table. The host's own service is taken out, so only the pass a test runs deletes anything.
[TestFixture]
public class FindingsRetentionTests : ApiFixture
{
    // The end of a month: 13 calendar months earlier is 28 February, not a fixed number of days.
    private static readonly DateTimeOffset Now = new(2027, 3, 31, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Limit = new(2026, 2, 28, 12, 0, 0, TimeSpan.Zero);

    // Postgres keeps microseconds.
    private static readonly TimeSpan Tick = TimeSpan.FromMicroseconds(1);

    protected override Action<IServiceCollection>? ConfigureTestServices
        => services => services.Remove(services.Single(service => service.ImplementationType == typeof(FindingsRetentionService)));

    // A test that fails may leave its trigger behind, and the next one would fail for it.
    [SetUp]
    public async Task EmptyTheFindingsAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            DROP TRIGGER IF EXISTS note_chunk ON finding;
            DROP TRIGGER IF EXISTS refuse_delete ON finding;
            DROP FUNCTION IF EXISTS note_chunk(), refuse_delete();
            DROP TABLE IF EXISTS deleted_chunk;
            TRUNCATE finding, finding_name, finding_installation;
            """);
    }

    [Test]
    public async Task Retention_WhenAFindingIsOlderThan13Months_ShouldDeleteItAndKeepANewerOne()
    {
        await using var connection = await OpenDatabaseAsync();
        await AddAsync(connection, "years.old", Limit.AddYears(-3));
        await AddAsync(connection, "just.older", Limit - Tick);
        await AddAsync(connection, "on.the.limit", Limit);
        await AddAsync(connection, "just.newer", Limit + Tick);
        // The longest the report reads is two periods of 180 days, the page two of 28.
        await AddAsync(connection, "report.reads", Now.AddDays(-360));
        await AddAsync(connection, "page.reads", Now.AddDays(-56));
        await AddAsync(connection, "now", Now);

        var deleted = await Sweeper().SweepAsync(10_000, CancellationToken.None);

        deleted.ShouldBe(2);
        (await NamesAsync(connection)).ShouldBe(["on.the.limit", "just.newer", "report.reads", "page.reads", "now"]);
    }

    [Test]
    public async Task Retention_WhenAPassDeletes_ShouldLeaveEveryOtherTableAsItWas()
    {
        await using var connection = await OpenDatabaseAsync();
        var old = Limit.AddYears(-1);
        await AddAsync(connection, "old", old);
        await connection.ExecuteAsync(
            """
            INSERT INTO finding_name (project_id, source, name, first_at) SELECT id, 'web', 'old', @old FROM project;
            INSERT INTO finding_installation (project_id, installation, first_at) SELECT id, 'notes.example.com', @old FROM project;
            """, new { old });
        var before = await RowCountsAsync(connection);

        await Sweeper().SweepAsync(10_000, CancellationToken.None);

        before["finding"].ShouldBe(1);
        before["finding_name"].ShouldBeGreaterThan(0);
        before["finding_installation"].ShouldBeGreaterThan(0);
        before["work_item"].ShouldBeGreaterThan(0);
        var expected = new SortedDictionary<string, long>(before, StringComparer.Ordinal) { ["finding"] = 0 };
        (await RowCountsAsync(connection)).ShouldBe(expected);
    }

    [Test]
    public async Task Retention_WhenThereAreMoreThanOneChunk_ShouldDeleteThemAll()
    {
        await using var connection = await OpenDatabaseAsync();
        for (var day = 1; day <= 7; day++)
        {
            await AddAsync(connection, "old", Limit.AddDays(-day));
        }

        await AddAsync(connection, "kept", Now);
        await connection.ExecuteAsync(
            """
            CREATE TABLE deleted_chunk (size int NOT NULL, transaction bigint NOT NULL);
            CREATE FUNCTION note_chunk() RETURNS trigger LANGUAGE plpgsql AS
                'BEGIN INSERT INTO deleted_chunk SELECT count(*), txid_current() FROM gone; RETURN NULL; END';
            CREATE TRIGGER note_chunk AFTER DELETE ON finding REFERENCING OLD TABLE AS gone FOR EACH STATEMENT EXECUTE FUNCTION note_chunk();
            """);

        var deleted = await Sweeper().SweepAsync(3, CancellationToken.None);

        deleted.ShouldBe(7);
        (await NamesAsync(connection)).ShouldBe(["kept"]);
        var chunks = (await connection.QueryAsync<(int Size, long Transaction)>("SELECT size, transaction FROM deleted_chunk WHERE size > 0")).ToList();
        chunks.Select(chunk => chunk.Size).ShouldBe([3, 3, 1]);
        chunks.Select(chunk => chunk.Transaction).Distinct().Count().ShouldBe(3);
    }

    [Test]
    public async Task Retention_WhenAnotherCopyHoldsSomeOldRows_ShouldDeleteTheRestWithoutWaiting()
    {
        await using var connection = await OpenDatabaseAsync();
        await AddAsync(connection, "held", Limit.AddDays(-2));
        await AddAsync(connection, "free", Limit.AddDays(-1));
        await using var other = await OpenDatabaseAsync();
        await using var held = await other.BeginTransactionAsync();
        await other.ExecuteAsync("SELECT id FROM finding WHERE name = 'held' FOR UPDATE", transaction: held);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var deleted = await Sweeper().SweepAsync(1, limit.Token);

        deleted.ShouldBe(1);
        (await NamesAsync(connection)).ShouldBe(["held"]);
    }

    [Test]
    public async Task Retention_WhenAPassFails_ShouldRunAgainTheNextDay()
    {
        await using var connection = await OpenDatabaseAsync();
        await AddAsync(connection, "old", Limit.AddDays(-1));
        await connection.ExecuteAsync(
            """
            CREATE FUNCTION refuse_delete() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RAISE EXCEPTION ''refused''; END';
            CREATE TRIGGER refuse_delete BEFORE DELETE ON finding FOR EACH STATEMENT EXECUTE FUNCTION refuse_delete();
            """);
        var time = new FakeTimeProvider(Now);
        var clock = new WatchedClock(time);
        var logger = new ChannelLogger<FindingsRetentionService>();
        using var service = new FindingsRetentionService(
            new FindingsRetentionSweeper(Host.Services.GetRequiredService<NpgsqlDataSource>(), clock), clock, logger);

        await service.StartAsync(CancellationToken.None);
        var sleep = await clock.NextSleepAsync();
        var first = await logger.NextAsync();
        var afterFirst = await NamesAsync(connection);
        await connection.ExecuteAsync("DROP TRIGGER refuse_delete ON finding; DROP FUNCTION refuse_delete()");
        time.Advance(sleep);
        var second = await logger.NextAsync();

        sleep.ShouldBe(TimeSpan.FromHours(24));
        first.Level.ShouldBe(LogLevel.Error);
        afterFirst.ShouldBe(["old"]);
        second.ShouldBe((LogLevel.Information, "Deleted 1 findings older than 13 months"));
        (await NamesAsync(connection)).ShouldBeEmpty();
        service.ExecuteTask.ShouldNotBeNull().IsCompleted.ShouldBeFalse();
        await service.StopAsync(CancellationToken.None);
    }

    [Test]
    public void Retention_WhenTheModuleIsAdded_ShouldRunAsAHostedService()
    {
        var services = new ServiceCollection();

        new FindingsRetentionServices().AddServices(services, new ConfigurationBuilder().Build());

        services.Where(service => service.ServiceType == typeof(IHostedService)).Select(service => service.ImplementationType)
            .ShouldBe([typeof(FindingsRetentionService)]);
    }

    private FindingsRetentionSweeper Sweeper()
        => new(Host.Services.GetRequiredService<NpgsqlDataSource>(), new FakeTimeProvider(Now));

    private static Task AddAsync(NpgsqlConnection connection, string name, DateTimeOffset at)
        => connection.ExecuteAsync(
            """
            INSERT INTO finding (project_id, at, received_at, source, installation, name, library)
            SELECT id, @at, @at, 'web', 'notes.example.com', @name, 'js/0.1.0' FROM project ORDER BY id LIMIT 1
            """, new { name, at });

    private static async Task<IReadOnlyList<string>> NamesAsync(NpgsqlConnection connection)
        => (await connection.QueryAsync<string>("SELECT name FROM finding ORDER BY at")).ToList();

    private static async Task<SortedDictionary<string, long>> RowCountsAsync(NpgsqlConnection connection)
    {
        var tables = await connection.QueryAsync<(string Table, long Rows)>(
            """
            SELECT table_name::text, (xpath('/row/n/text()', query_to_xml(format('SELECT count(*) AS n FROM %I', table_name), false, true, '')))[1]::text::bigint
            FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
            """);
        return new SortedDictionary<string, long>(tables.ToDictionary(t => t.Table, t => t.Rows), StringComparer.Ordinal);
    }
}
