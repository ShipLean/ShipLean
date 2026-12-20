using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Application.Features.Rituals.Scheduling;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Rituals;

namespace ShipLean.WebApi.Tests.Rituals.Scheduling;

// Two nodes (two hosts on one database) tick at once over 20 due rituals, ten times. Each due time ends with exactly one run, and no
// node had a ritual fail. The row lock (FOR UPDATE) is what prevents a double start, with the unique index behind it; SKIP LOCKED only
// keeps the nodes from waiting for each other, and RitualSchedulerLockTests covers that. The run starter is the plain row writer, one instance for both hosts.
[TestFixture]
public class RitualSchedulerClusterTests : ApiFixture
{
    private const int Rituals = 20;
    private const int Rounds = 10;

    private readonly RowWritingRitualRunStarter _starter = new();
    private ShipLeanHost _second = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.Replace(ServiceDescriptor.Singleton<IRitualRunStarter>(_starter));

    [OneTimeSetUp]
    public void StartSecondNode() => _second = ShipLeanHost.Start(ConnectionString, ConfigureTestServices);

    [OneTimeTearDown]
    public async Task StopSecondNode()
    {
        if (_second != null)
        {
            await _second.DisposeAsync();
        }
    }

    [Test]
    public async Task Tick_WhenTwoNodesTickAtOnce_ShouldStartEachDueTimeOnce()
    {
        await using var connection = await OpenDatabaseAsync();
        await using var firstScope = Host.Services.CreateAsyncScope();
        await using var secondScope = _second.Services.CreateAsyncScope();
        var first = firstScope.ServiceProvider.GetRequiredService<RitualScheduler>();
        var second = secondScope.ServiceProvider.GetRequiredService<RitualScheduler>();

        for (var round = 0; round < Rounds; round++)
        {
            var at = TimeProvider.System.GetUtcNow().AddMinutes(-10);
            var due = new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, at.Minute, 0, TimeSpan.Zero);
            var ids = new List<Guid>();
            for (var i = 0; i < Rituals; i++)
            {
                ids.Add(await new RitualSeeds(SeedIds.Projects.Ship).WithCron($"{due.Minute} * * * *").WithNextDueAt(due).InsertAsync(connection));
            }

            var results = await Task.WhenAll(first.TickAsync(CancellationToken.None), second.TickAsync(CancellationToken.None));

            var runs = (await connection.QueryAsync<(Guid RitualId, DateTimeOffset ScheduledFor)>(
                "SELECT ritual_id, scheduled_for FROM ritual_run WHERE ritual_id = ANY(@ids)", new { ids = ids.ToArray() })).ToList();
            runs.Select(r => (r.RitualId, r.ScheduledFor)).Order().ShouldBe(ids.Select(id => (id, due)).Order(), $"round {round}");
            (results.Sum(r => r.Claimed), results.Sum(r => r.Failed)).ShouldBe((Rituals, 0), $"round {round}");
            (await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM ritual WHERE id = ANY(@ids) AND next_due_at = @next", new { ids = ids.ToArray(), next = due.AddHours(1) })).ShouldBe(Rituals);
        }
    }
}
