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

    // Inside the create's transaction (the new story is already in): the oldest open story with the tag, when it is not the new one (it has the highest number).
    private const string OtherOpenSql =
        """
        SELECT w.key
        FROM work_item w
        JOIN state s ON s.id = w.state_id
        WHERE w.project_id = @projectId AND w.type = 'story' AND s.category NOT IN ('completed', 'removed') AND @tag = ANY(w.tags)
          AND w.number < (SELECT max(number) FROM work_item WHERE project_id = @projectId)
        ORDER BY w.number
        LIMIT 1
        """;

    // Thrown from the create's hook to roll the new story back when another click made one first.
    public sealed class StoryAlreadyOpenException(string key) : Exception
    {
        public string Key { get; } = key;
    }

    public async Task<IReadOnlyDictionary<string, string>> OpenAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var found = await connection.QueryAsync<(string Tag, string Key)>(new CommandDefinition(OpenSql, new { projectId }, cancellationToken: cancellationToken));
        return found.ToDictionary(f => f.Tag[TagPrefix.Length..], f => f.Key);
    }

    public async Task<string> AddAsync(Guid projectId, DesignCheckDto check, string repo, CancellationToken cancellationToken = default)
    {
        var info = DesignCheckCatalogue.Find(check.Id) ?? throw ApiException.NotFound("There is no such check.");
        var tag = TagPrefix + check.Id;
        var open = await OpenAsync(projectId, cancellationToken);
        if (open.TryGetValue(check.Id, out var existing))
        {
            return existing;
        }

        var changes = new WorkItemChanges
        {
            Description = new FieldSet<string>(Description(info, check, repo)),
            Tags = new FieldSet<IReadOnlyList<string>>([tag]),
        };

        // The store holds the project's lock for the whole create, so two clicks queue there; the second one's hook finds the first one's story and rolls its own back.
        var options = WriteOptions.User with
        {
            InTransaction = async (transaction, token) =>
            {
                var other = await transaction.Connection!.QuerySingleOrDefaultAsync<string>(new CommandDefinition(OtherOpenSql, new { projectId, tag }, transaction, cancellationToken: token));
                if (other is not null)
                {
                    throw new StoryAlreadyOpenException(other);
                }
            },
        };
        try
        {
            var created = await store.CreateAsync(
                new WorkItemCreate(projectId, WorkItemTypeId.Story, $"Design check {check.Id}: {check.Name}", null, null, changes), options, cancellationToken);
            return created.Written?.Key ?? throw new InvalidOperationException("The store answered a conflict for a new story.");
        }
        catch (StoryAlreadyOpenException found)
        {
            return found.Key;
        }
    }

    private static string Description(DesignCheckInfo info, DesignCheckDto check, string repo)
    {
        var prompt = check.FixPrompt ?? string.Empty;
        var fence = new string('`', Math.Max(3, LongestBacktickRun(prompt) + 1));
        return $"""
            **Found in {repo}:** {check.Found}

            **The rule:** {info.Rule}

            The standard: [{DesignRules.StandardUrl}]({DesignRules.StandardUrl})

            Fix prompt:

            {fence}
            {prompt}
            {fence}
            """;
    }

    private static int LongestBacktickRun(string text)
    {
        int longest = 0, run = 0;
        foreach (var c in text)
        {
            run = c == '`' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        return longest;
    }
}
