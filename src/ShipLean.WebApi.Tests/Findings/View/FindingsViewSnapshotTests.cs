using Dapper;

namespace ShipLean.WebApi.Tests.Findings.View;

// The page is read in one snapshot. A lock on finding holds the request between its reads while an event is stored.
[TestFixture]
public class FindingsViewSnapshotTests : FindingsViewFixture
{
    private const string Waiting =
        """
        SELECT EXISTS (
            SELECT 1 FROM pg_locks l
            JOIN pg_database d ON d.oid = l.database AND d.datname = current_database()
            WHERE l.relation = 'finding'::regclass AND NOT l.granted)
        """;

    [Test]
    public async Task FindingsView_WhenAnEventIsStoredWhileThePageLoads_ShouldCountItNowhere()
    {
        await using var project = await ArrangeAsync();
        await project.Rows.AddAsync("note.shared", DaysAgo(1));
        await using var writer = await OpenDatabaseAsync();
        await using var watcher = await OpenDatabaseAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.ExecuteAsync("LOCK TABLE finding IN ACCESS EXCLUSIVE MODE");

        var loading = ViewAsync(project);
        using (var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
        {
            while (!await watcher.ExecuteScalarAsync<bool>(new CommandDefinition(Waiting, cancellationToken: patience.Token)))
            {
                patience.Token.ThrowIfCancellationRequested();
            }
        }
        var rows = new FindingRows(writer, project.ProjectId);
        await rows.AddAsync("note.shared", DaysAgo(1), people: 1);
        await rows.AddAsync("create_note", DaysAgo(1), 2, "mcp", "late.example.com", people: 1, agent: "Cursor");
        await transaction.CommitAsync();
        var view = await loading;

        view.Installations.Select(installation => installation.Name).ShouldBe(["app.example.com"]);
        view.ActivePeopleLabel.ShouldBeNull();
        view.Names.Select(name => (name.Name, name.UsesLabel, name.PeopleLabel)).ShouldBe([("note.shared", "1", "–")]);
        view.Agents.ShouldBeNull();
    }
}
