using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Events;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using static ShipLean.WebApi.Tests.Backlog.Stories.BulkWriteWire;

namespace ShipLean.WebApi.Tests.Backlog.Stories;

// D4: what a full 100-row action costs on the local Postgres, three runs each. The bound is relative (SHIP-2425): in every run the
// same change is also made to another 100 rows one call at a time (a PATCH each, or a reorder each for a placement), on the same
// database just before the bulk call, and the bulk call has to beat it. That is the claim the bulk endpoint exists to make, and a
// loaded host slows both sides together, where a fixed wall-clock limit failed on main at load ~14. The numbers are printed so the
// report can quote them. A second writer patches an unrelated story during the first bulk run, to see the project lock hold it up.
[TestFixture]
public class BulkWriteMeasureTests : ApiFixture
{
    private const int Rows = 100;
    private static readonly Guid Project = SeedIds.Projects.Ship;

    [Test]
    public async Task Bulk_WhenHundredRowsMoveToSprint_ShouldBeatOneByOne()
    {
        static JsonObject Changes(int run) => Sprint(run % 2 == 0 ? SeedIds.Sprints.Sprint26 : null);
        var runs = await MeasureAsync("sprint move", (row, run) => Item(row.Id, row.Revision, Changes(run), null), (rows, run) => PatchEachAsync(rows, Changes(run)));
        runs.ShouldAllBe(run => run.Bulk < run.OneByOne);
    }

    [Test]
    public async Task Bulk_WhenHundredRowsMoveToTop_ShouldBeatOneByOne()
    {
        var runs = await MeasureAsync("block to top", (row, _) => Item(row.Id, row.Revision, null, Slot("first")), (rows, _) => ReorderEachToTopAsync(rows));
        runs.ShouldAllBe(run => run.Bulk < run.OneByOne);
    }

    [Test]
    public async Task Bulk_WhenHundredRowsGetPoints_ShouldBeatOneByOne()
    {
        var runs = await MeasureAsync("points", (row, run) => Item(row.Id, row.Revision, Points(run + 1), null), (rows, run) => PatchEachAsync(rows, Points(run + 1)));
        runs.ShouldAllBe(run => run.Bulk < run.OneByOne);
    }

    private async Task<List<(TimeSpan Bulk, TimeSpan OneByOne)>> MeasureAsync(
        string name,
        Func<(Guid Id, int Revision), int, JsonObject> item,
        Func<List<(Guid Id, int Revision)>, int, Task<List<(Guid Id, int Revision)>>> oneByOne)
    {
        var rows = await CreateManyAsync(Api, Project, Rows, name);
        var baselineRows = await CreateManyAsync(Api, Project, Rows, $"{name} one by one");
        var bystander = await CreateAsync(Api, Project, $"{name} bystander");
        var delivered = Channel.CreateUnbounded<ProjectEvent>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(Project, projectEvent =>
        {
            delivered.Writer.TryWrite(projectEvent);
            return Task.CompletedTask;
        });
        var revisions = rows.ToList();
        var runs = new List<(TimeSpan, TimeSpan)>();
        for (var run = 0; run < 3; run++)
        {
            var baselineClock = Stopwatch.StartNew();
            baselineRows = await oneByOne(baselineRows, run);
            baselineClock.Stop();
            await CountEventsAsync(delivered.Reader, Rows);

            var other = run == 0 ? Task.Run(() => TimedPatchAsync(bystander.Id, bystander.Revision)) : null;
            var clock = Stopwatch.StartNew();
            var body = await BulkAsync(Api, Project, [.. revisions.Select(r => item(r, run))]);
            clock.Stop();
            body.GetProperty("stale").GetArrayLength().ShouldBe(0);
            revisions = [.. body.GetProperty("written").EnumerateArray().Select(w => (w.GetProperty("id").GetGuid(), w.GetProperty("revision").GetInt32()))];
            var bystanderMs = other is null ? "" : $", concurrent PATCH of another story {(await other).TotalMilliseconds:F0} ms";
            var published = await CountEventsAsync(delivered.Reader, other is null ? Rows : Rows + 1);
            await TestContext.Out.WriteLineAsync(
                $"MEASURE {name} run {run + 1}: {clock.ElapsedMilliseconds} ms for {Rows} rows, {published} events{bystanderMs}; one by one {baselineClock.ElapsedMilliseconds} ms");
            runs.Add((clock.Elapsed, baselineClock.Elapsed));
        }

        return runs;
    }

    // Reads until the expected number of events has arrived, which also proves none is missing; extras after it are caught by the next count.
    private static async Task<int> CountEventsAsync(ChannelReader<ProjectEvent> reader, int expected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var count = 0;
        while (count < expected)
        {
            await reader.ReadAsync(timeout.Token);
            count++;
        }

        return count;
    }

    // The baseline for a field change: the same change sent as one PATCH per row, in order.
    private async Task<List<(Guid Id, int Revision)>> PatchEachAsync(List<(Guid Id, int Revision)> rows, JsonObject changes)
    {
        var written = new List<(Guid, int)>();
        foreach (var (id, revision) in rows)
        {
            using var response = await Api.PatchJsonAsync($"api/work-items/{id}", new JsonObject { ["expectedRevision"] = revision, ["changes"] = changes.DeepClone() });
            written.Add((id, (await ReadAsync(response)).GetProperty("revision").GetInt32()));
        }

        return written;
    }

    // The baseline for "block to top": the same block moved to the top of the backlog one reorder per row, last row first, each above the
    // one before, so the block lands on top in its own order as the bulk "first" slot puts it.
    private async Task<List<(Guid Id, int Revision)>> ReorderEachToTopAsync(List<(Guid Id, int Revision)> rows)
    {
        var block = rows.Select(r => r.Id).ToHashSet();
        Guid top;
        await using (var database = await OpenDatabaseAsync())
        {
            top = (await BacklogOrderAsync(database, Project)).First(id => !block.Contains(id));
        }

        var written = new List<(Guid, int)>();
        foreach (var (id, revision) in Enumerable.Reverse(rows))
        {
            using var response = await Api.PostJsonAsync($"api/work-items/{id}/reorder", new JsonObject { ["expectedRevision"] = revision, ["beforeItemId"] = top });
            written.Add((id, (await ReadAsync(response)).GetProperty("revision").GetInt32()));
            top = id;
        }

        written.Reverse();
        return written;
    }

    private async Task<TimeSpan> TimedPatchAsync(Guid id, int revision)
    {
        var clock = Stopwatch.StartNew();
        using var response = await Api.PatchJsonAsync($"api/work-items/{id}", new JsonObject { ["expectedRevision"] = revision, ["changes"] = new JsonObject { ["title"] = new JsonObject { ["value"] = "Bystander" } } });
        response.EnsureSuccessStatusCode();
        return clock.Elapsed;
    }
}
