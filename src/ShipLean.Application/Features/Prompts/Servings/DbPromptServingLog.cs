using Dapper;
using Npgsql;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Servings;

// Writes on its own connection: a serving never rolls back with, or waits on, a caller's transaction.
// A file open's item is whatever the agent said, so it is kept only when it is an item of the project.
public sealed class DbPromptServingLog(NpgsqlDataSource dataSource) : IPromptServingLog
{
    public async Task RecordAsync(PromptServing serving, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var prompt = PromptKeys.ToWire(serving.Key);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO prompt_serving (id, project_id, prompt, version, version_id, built_in_hash, agent, client_name, client_source, item_key, user_id, served_at, file)
            VALUES (@id, @projectId, @prompt, @version,
                    (SELECT id FROM prompt_version WHERE project_id = @projectId AND prompt = @prompt AND number = @version),
                    @hash, @agent, @clientName, @clientSource,
                    CASE WHEN @file::text IS NULL THEN @itemKey::text
                         ELSE (SELECT key FROM work_item WHERE project_id = @projectId AND key = upper(btrim(@itemKey::text))) END,
                    @userId, @servedAt, @file)
            """,
            new
            {
                id = Guid.NewGuid(), projectId = serving.ProjectId, prompt, version = serving.Version, hash = serving.BuiltInHash, agent = serving.Agent,
                clientName = serving.ClientName, clientSource = serving.ClientSource, itemKey = serving.ItemKey, userId = serving.UserId,
                servedAt = serving.ServedAt.UtcDateTime, file = serving.File,
            },
            cancellationToken: cancellationToken));
    }
}
