using Dapper;
using Npgsql;

namespace ShipLean.Application.Features.Findings.Intake;

internal sealed record FindingsProject(Guid Id, Guid Salt);

// The collector's SQL (K3). One batch is one transaction: its new names, its new installations and its events.
internal sealed class FindingsStore(NpgsqlDataSource dataSource)
{
    private const int MostNames = 500;
    private const int MostInstallations = 1000;

    public async Task<FindingsProject?> FindProjectAsync(string app, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<FindingsProject>(new CommandDefinition(
            "SELECT id AS Id, findings_salt AS Salt FROM project WHERE findings_enabled AND lower(findings_app_name) = lower(@app)",
            new { app }, cancellationToken: cancellationToken));
    }

    // now is the server's time the batch arrived; times has each event's own, in the batch's order.
    public async Task InsertAsync(
        FindingsProject project, FindingsBatch batch, FindingsClient client, DateTimeOffset now, IReadOnlyList<DateTimeOffset> times,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var names = batch.Events.Select(e => e.Name).Distinct().ToArray();
        var installations = batch.Events.Select(e => e.Installation).Distinct().ToArray();
        var known = await ReadKnownAsync(transaction, project.Id, batch.Source, names, installations, cancellationToken);
        var kept = Enumerable.Range(0, batch.Events.Count).ToList();

        // Only something new can pass a limit. Its batches take turns, and read again once it is theirs.
        if (known.Names.Count < names.Length || known.Installations.Count < installations.Length)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "SELECT pg_advisory_xact_lock(hashtextextended('findings:' || @id::text, 0))", new { project.Id }, transaction,
                cancellationToken: cancellationToken));
            known = await ReadKnownAsync(transaction, project.Id, batch.Source, names, installations, cancellationToken);
            kept = await AddNewAsync(transaction, project.Id, batch, known, now, cancellationToken);
        }

        await InsertEventsAsync(transaction, project, batch, client, now, times, kept, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    // Which of the batch's names and installations the project already has.
    private static async Task<(HashSet<string> Names, HashSet<string> Installations)> ReadKnownAsync(
        NpgsqlTransaction transaction, Guid projectId, string source, string[] names, string[] installations,
        CancellationToken cancellationToken)
    {
        var knownNames = await transaction.Connection!.QueryAsync<string>(new CommandDefinition(
            "SELECT name FROM finding_name WHERE project_id = @projectId AND source = @source AND name = ANY(@names)",
            new { projectId, source, names }, transaction, cancellationToken: cancellationToken));
        var knownInstallations = await transaction.Connection!.QueryAsync<string>(new CommandDefinition(
            "SELECT installation FROM finding_installation WHERE project_id = @projectId AND installation = ANY(@installations)",
            new { projectId, installations }, transaction, cancellationToken: cancellationToken));
        return ([.. knownNames], [.. knownInstallations]);
    }

    // Takes the events in the batch's order, leaving out one that would add a name or an installation past its limit, and
    // writes what the kept ones add. Returns the indexes of the kept ones. The caller holds the project's lock.
    private static async Task<List<int>> AddNewAsync(
        NpgsqlTransaction transaction, Guid projectId, FindingsBatch batch, (HashSet<string> Names, HashSet<string> Installations) known,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var counts = await transaction.Connection!.QuerySingleAsync<(long Names, long Installations)>(new CommandDefinition(
            """
            SELECT (SELECT count(*) FROM finding_name WHERE project_id = @projectId AND source = @Source),
                   (SELECT count(*) FROM finding_installation WHERE project_id = @projectId)
            """,
            new { projectId, batch.Source }, transaction, cancellationToken: cancellationToken));
        var newNames = new List<string>();
        var newInstallations = new List<string>();
        var kept = new List<int>();
        for (var i = 0; i < batch.Events.Count; i++)
        {
            var e = batch.Events[i];
            var newName = !known.Names.Contains(e.Name);
            var newInstallation = !known.Installations.Contains(e.Installation);
            if ((newName && counts.Names + newNames.Count >= MostNames)
                || (newInstallation && counts.Installations + newInstallations.Count >= MostInstallations))
            {
                continue;
            }

            if (newName)
            {
                known.Names.Add(e.Name);
                newNames.Add(e.Name);
            }

            if (newInstallation)
            {
                known.Installations.Add(e.Installation);
                newInstallations.Add(e.Installation);
            }

            kept.Add(i);
        }

        await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO finding_name (project_id, source, name, first_at)
            SELECT @projectId, @Source, n.name, @now FROM unnest(@names::text[]) AS n (name);
            INSERT INTO finding_installation (project_id, installation, first_at)
            SELECT @projectId, i.installation, @now FROM unnest(@installations::text[]) AS i (installation);
            """,
            new { projectId, batch.Source, now, names = newNames.ToArray(), installations = newInstallations.ToArray() },
            transaction, cancellationToken: cancellationToken));
        return kept;
    }

    private static async Task InsertEventsAsync(
        NpgsqlTransaction transaction, FindingsProject project, FindingsBatch batch, FindingsClient client, DateTimeOffset now,
        IReadOnlyList<DateTimeOffset> times, List<int> kept, CancellationToken cancellationToken)
    {
        var events = kept.Select(i => batch.Events[i]).ToArray();
        await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO finding (project_id, at, received_at, source, installation, name, number, outcome, duration_ms, person, agent,
                                 browser, os, device, language, tags, library)
            SELECT @projectId, e.at, @now, @Source, e.installation, e.name, e.number, e.outcome, e.duration_ms, e.person, e.agent,
                   @Browser, @Os, @Device, @Language, e.tags::jsonb, @Library
            FROM unnest(@ats::timestamptz[], @installations::text[], @names::text[], @numbers::double precision[], @outcomes::text[],
                        @durations::integer[], @people::bytea[], @agents::text[], @tags::text[]) WITH ORDINALITY
                 AS e (at, installation, name, number, outcome, duration_ms, person, agent, tags, position)
            ORDER BY e.position
            """,
            new
            {
                projectId = project.Id, now, batch.Source, batch.Library, client.Browser, client.Os, client.Device, client.Language,
                ats = kept.Select(i => times[i]).ToArray(),
                installations = events.Select(e => e.Installation).ToArray(),
                names = events.Select(e => e.Name).ToArray(),
                numbers = events.Select(e => e.Number).ToArray(),
                outcomes = events.Select(e => e.Outcome).ToArray(),
                durations = events.Select(e => e.DurationMs).ToArray(),
                people = events.Select(e => e.Person is null ? null : FindingsPersonHash.Of(project.Salt, e.Installation, e.Person)).ToArray(),
                agents = events.Select(e => e.Agent).ToArray(),
                tags = events.Select(e => e.Tags).ToArray(),
            },
            transaction, cancellationToken: cancellationToken));
    }
}
