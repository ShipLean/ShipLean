using Dapper;
using Npgsql;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.Design;

// A failing check as a story: tagged design-check-<id>, so the page shows its key and a second click finds it instead of making another.
public sealed class DesignCheckStories(NpgsqlDataSource dataSource, IWorkItemStore store) : IDesignCheckStories
{
    private const string TagPrefix = "design-check-";

    // The newest story per tag that is neither Completed nor Removed.
    private const string OpenSql =
        """
        SELECT DISTINCT ON (tag.name) tag.name AS tag, w.key
        FROM work_item w
        JOIN state s ON s.id = w.state_id
        CROSS JOIN LATERAL unnest(w.tags) AS tag(name)
        WHERE w.project_id = @projectId AND w.type = 'story' AND s.category NOT IN ('completed', 'removed') AND tag.name LIKE 'design-check-%'
        ORDER BY tag.name, w.created_at DESC, w.id
        """;

    private const string LockSql = "SELECT pg_advisory_lock(hashtextextended(@name, 0))";

    private const string UnlockSql = "SELECT pg_advisory_unlock(hashtextextended(@name, 0))";

    public async Task<IReadOnlyDictionary<string, string>> OpenAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var found = await connection.QueryAsync<(string Tag, string Key)>(new CommandDefinition(OpenSql, new { projectId }, cancellationToken: cancellationToken));
        return found.ToDictionary(f => f.Tag[TagPrefix.Length..], f => f.Key);
    }

    public async Task<string> AddAsync(Guid projectId, DesignCheckDto check, string repo, CancellationToken cancellationToken = default)
    {
        var info = DesignCheckCatalogue.Find(check.Id) ?? throw ApiException.NotFound("There is no such check.");
        var name = $"{projectId}:{TagPrefix}{check.Id}";

        // One lock per project and check, held on its own connection across the find and the create, so two clicks at once make one story.
        await using var guard = await dataSource.OpenConnectionAsync(cancellationToken);
        await guard.ExecuteAsync(new CommandDefinition(LockSql, new { name }, cancellationToken: cancellationToken));
        try
        {
            var open = await OpenAsync(projectId, cancellationToken);
            if (open.TryGetValue(check.Id, out var existing))
            {
                return existing;
            }

            var changes = new WorkItemChanges
            {
                Description = new FieldSet<string>(Description(info, check, repo)),
                Tags = new FieldSet<IReadOnlyList<string>>([TagPrefix + check.Id]),
            };
            var created = await store.CreateAsync(
                new WorkItemCreate(projectId, WorkItemTypeId.Story, $"Design check {check.Id}: {check.Name}", null, null, changes), WriteOptions.User, cancellationToken);
            return created.Written?.Key ?? throw new InvalidOperationException("The store answered a conflict for a new story.");
        }
        finally
        {
            await guard.ExecuteAsync(new CommandDefinition(UnlockSql, new { name }, cancellationToken: CancellationToken.None));
        }
    }

    private static string Description(DesignCheckInfo info, DesignCheckDto check, string repo)
        => $"""
            **Found in {repo}:** {check.Found}

            **The rule:** {info.Rule}

            The standard: [{DesignRules.StandardUrl}]({DesignRules.StandardUrl})

            Fix prompt:

            ```
            {check.FixPrompt}
            ```
            """;
}
