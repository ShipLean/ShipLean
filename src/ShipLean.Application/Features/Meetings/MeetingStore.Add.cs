using System.Text.Json;
using Dapper;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Meetings;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Features.Meetings;

public sealed partial class MeetingStore
{
    private const int MaxTitleLength = 255;

    private static readonly string MeetingType = WorkItemTypeId.Meeting.ToString().ToLowerInvariant();

    // The key is taken with an UPDATE, which holds the project row until commit: concurrent adds queue here, so keys never repeat.
    private const string ReserveKeySql =
        "UPDATE project SET next_item_number = next_item_number + 1 WHERE id = @projectId RETURNING key || '-' || (next_item_number - 1) AS key, next_item_number - 1 AS number";

    private const string RecordedStateSql = "SELECT id FROM state WHERE project_id = @projectId AND type = @type AND category <> 'removed' ORDER BY sort_order LIMIT 1";

    private const string InsertWorkItemSql = """
        INSERT INTO work_item (id, project_id, number, key, type, title, state_id, backlog_order, created_by, created_at, changed_by, changed_at, state_changed_at)
        VALUES (@id, @projectId, @number, @key, @type, @title, @stateId, '9' || lpad(@number::text, 7, '0'), @actor, @at, @actor, @at, @at)
        """;

    private const string InsertMeetingSql =
        "INSERT INTO meeting (work_item_id, started_at, duration_minutes, source, external_id, transcript, summary) VALUES (@id, @startedAt, @durationMinutes, @source, @externalId, @transcript, @summary)";

    private const string InsertAttendeeSql =
        "INSERT INTO meeting_attendee (id, work_item_id, sort_order, name_text, user_id) VALUES (gen_random_uuid(), @id, @sortOrder, @name, @userId)";

    private const string InsertRevisionSql = """
        INSERT INTO revision (work_item_id, rev, changed_by, changed_at, agent_name, changes)
        VALUES (@id, 1, @actor, @at, @agentName, @changes::jsonb)
        """;

    public async Task<AddMeetingResultDto> AddAsync(Guid projectId, AddMeetingRequest request, CancellationToken cancellationToken = default)
    {
        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            throw ApiException.Validation("A meeting needs a title.", "title");
        }

        if (title.Length > MaxTitleLength)
        {
            throw ApiException.Validation($"A meeting title can be at most {MaxTitleLength} characters.", "title");
        }

        if (request.StartedAt == default)
        {
            throw ApiException.Validation("A meeting needs a start time.", "startedAt");
        }

        if (request.DurationMinutes is <= 0)
        {
            throw ApiException.Validation("A meeting's duration must be more than zero minutes.", "durationMinutes");
        }

        var source = MeetingSources.Parse(request.Source);
        var externalId = ExternalIdOf(request.ExternalId);
        ValidateExternalId(externalId);
        var matches = await matcher.MatchAsync(projectId, request.Attendees ?? [], cancellationToken);
        var id = Guid.NewGuid();
        string key;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            var reserved = await connection.QuerySingleOrDefaultAsync<ReservedKey>(new CommandDefinition(ReserveKeySql, new { projectId }, transaction, cancellationToken: cancellationToken))
                ?? throw ApiException.NotFound("Project not found.");
            key = reserved.Key;
            if (externalId is not null)
            {
                await RequireExternalIdFreeAsync(connection, transaction, projectId, id, externalId, AddAction, cancellationToken);
            }

            var stateId = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(RecordedStateSql, new { projectId, type = MeetingType }, transaction, cancellationToken: cancellationToken))
                ?? throw ApiException.Validation("A meeting has no Recorded state.");
            var at = time.GetUtcNow();
            await connection.ExecuteAsync(new CommandDefinition(
                InsertWorkItemSql, new { id, projectId, reserved.Number, key, type = MeetingType, title, stateId, actor = currentUser.Id, at }, transaction, cancellationToken: cancellationToken));
            await connection.ExecuteAsync(new CommandDefinition(
                InsertMeetingSql,
                new { id, startedAt = request.StartedAt.ToUniversalTime(), durationMinutes = request.DurationMinutes, source = source is { } known ? MeetingSources.ToStored(known) : null, externalId, transcript = request.Transcript, summary = request.Summary },
                transaction, cancellationToken: cancellationToken));
            for (var i = 0; i < matches.Count; i++)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    InsertAttendeeSql, new { id, sortOrder = i + 1, name = matches[i].Name, userId = matches[i].MemberId }, transaction, cancellationToken: cancellationToken));
            }

            // The history holds the title only: the transcript and summary never reach a revision.
            FieldChange[] changes = [new("title", JsonSerializer.SerializeToElement<string?>(null, PersistedJson.Options), JsonSerializer.SerializeToElement(title, PersistedJson.Options), null, null)];
            await connection.ExecuteAsync(new CommandDefinition(
                InsertRevisionSql,
                new { id, actor = currentUser.Id, at, agentName = AgentStamp.Of(currentAgent), changes = JsonSerializer.Serialize(changes, PersistedJson.Options) },
                transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
        }

        if (source is { } added)
        {
            TrackSourceSet(projectId, AddAction, MeetingSources.ToStored(added));
        }

        await events.PublishAsync(new WorkItemCreated(projectId, id, key, WorkItemTypeId.Meeting, null));
        return new AddMeetingResultDto(await ReadDtoAsync(key, false, cancellationToken), matches);
    }

    private sealed record ReservedKey(string Key, int Number);
}
