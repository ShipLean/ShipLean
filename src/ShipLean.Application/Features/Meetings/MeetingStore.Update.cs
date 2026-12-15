using System.Globalization;
using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Usage;
using ShipLean.Core;

namespace ShipLean.Application.Features.Meetings;

public sealed partial class MeetingStore
{
    private const string LockSql = """
        SELECT w.id AS Id, w.project_id AS ProjectId, w.revision AS Revision, w.title AS Title,
               m.started_at AS StartedAt, m.duration_minutes AS DurationMinutes, m.source AS Source, m.external_id AS ExternalId,
               coalesce(m.summary, '') AS Summary, coalesce(m.transcript, '') AS Transcript
        FROM work_item w
        JOIN meeting m ON m.work_item_id = w.id
        JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
        WHERE w.key = @key
        FOR UPDATE OF w, m
        """;

    private const string AttendeesSql = """
        SELECT t.sort_order AS Position, t.user_id AS MemberId, t.name_text AS Name, u.name AS MemberName
        FROM meeting_attendee t LEFT JOIN app_user u ON u.id = t.user_id
        WHERE t.work_item_id = @id
        """;

    private const string MemberNamesSql = "SELECT id, name FROM app_user WHERE id = ANY(@ids)";

    private const string MembersSql = "SELECT user_id FROM project_member WHERE project_id = @projectId AND archived_at IS NULL AND user_id = ANY(@ids)";

    private const string UpdateWorkItemSql = "UPDATE work_item SET title = @title, revision = @revision, changed_by = @actor, changed_at = @at WHERE id = @id";

    private const string UpdateMeetingSql = """
        UPDATE meeting SET
            started_at = @startedAt, duration_minutes = @duration, source = @source, external_id = @externalId, summary = @summary, transcript = @transcript,
            transcript_edited_at = coalesce(@transcriptEditedAt, transcript_edited_at), transcript_edited_by = coalesce(@transcriptEditedBy, transcript_edited_by)
        WHERE work_item_id = @id
        """;

    private const string SetAttendeeSql = "UPDATE meeting_attendee SET user_id = @memberId WHERE work_item_id = @id AND sort_order = @position";

    private const string InsertEditRevisionSql = """
        INSERT INTO revision (work_item_id, rev, changed_by, changed_at, agent_name, changes)
        VALUES (@id, @revision, @actor, @at, @agentName, @changes::jsonb)
        """;

    private const string TranscriptField = "transcript";
    private const string SummaryField = "summary";
    private const string EditedLabel = "edited";

    // A request that changes nothing (every value already as sent) leaves the revision and changed_at alone.
    // One transaction: the revision is checked, the changed fields written, and a transcript or summary overwritten for good. The history
    // entry for those two says "edited" and nothing else; the text is in no revision, no search row and no log line.
    public async Task<MeetingDto> UpdateAsync(string key, UpdateMeetingRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Title is { } title && string.IsNullOrWhiteSpace(title))
        {
            throw ApiException.Validation("A meeting needs a title.", "title");
        }

        if (request.DurationMinutes is <= 0)
        {
            throw ApiException.Validation("The duration must be more than zero minutes.", "durationMinutes");
        }

        var started = ResolveStart(request);
        var resolvedMembers = new List<Guid>();
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            var current = await connection.QuerySingleOrDefaultAsync<LockedMeeting>(new CommandDefinition(LockSql, new { key }, transaction, cancellationToken: cancellationToken))
                ?? throw ApiException.NotFound("Meeting not found.");
            if (request.Revision != current.Revision)
            {
                throw ApiException.Conflict("This meeting was changed by someone else. Read it again and repeat your change.");
            }

            var applied = await ApplyAttendeesAsync(connection, transaction, current, request.Attendees, cancellationToken);
            resolvedMembers.AddRange(applied.Resolved);
            await WriteAsync(connection, transaction, current, request, started, applied.Changes, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TrackEdits(current.ProjectId, request, current, resolvedMembers.Count);
        }

        return await ReadDtoAsync(key, false, cancellationToken);
    }

    // The new start: StartedAt as sent, or the local date and time read in the viewer's zone (both together, never with StartedAt).
    private DateTimeOffset? ResolveStart(UpdateMeetingRequest request)
    {
        if (request.StartedLocalDate is null && request.StartedLocalTime is null)
        {
            return request.StartedAt;
        }

        if (request.StartedAt is not null)
        {
            throw ApiException.Validation("Send the start as startedAt, or as startedLocalDate with startedLocalTime, not both.", "startedLocalDate");
        }

        if (!DateOnly.TryParseExact(request.StartedLocalDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            throw ApiException.Validation("The start date must be a day as yyyy-MM-dd.", "startedLocalDate");
        }

        if (!TimeOnly.TryParseExact(request.StartedLocalTime, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var timeOfDay))
        {
            throw ApiException.Validation("The start time must be a time as HH:mm.", "startedLocalTime");
        }

        return DisplayDate.FromLocal(day, timeOfDay, viewerZone.Zone);
    }

    private async Task WriteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, LockedMeeting current, UpdateMeetingRequest request, DateTimeOffset? requestedStart, IReadOnlyList<FieldChange> attendeeChanges, CancellationToken cancellationToken)
    {
        var at = time.GetUtcNow();
        var newTitle = request.Title?.Trim() ?? current.Title;
        var transcriptEdited = request.Transcript is { } transcript && transcript != current.Transcript;
        var summaryEdited = request.Summary is { } summary && summary != current.Summary;
        var changes = new List<FieldChange>();
        if (newTitle != current.Title)
        {
            changes.Add(new FieldChange("title", JsonSerializer.SerializeToElement(current.Title, PersistedJson.Options), JsonSerializer.SerializeToElement(newTitle, PersistedJson.Options), null, null));
        }

        if (transcriptEdited)
        {
            changes.Add(Edited(TranscriptField));
        }

        if (summaryEdited)
        {
            changes.Add(Edited(SummaryField));
        }

        changes.AddRange(attendeeChanges);
        var started = requestedStart ?? current.StartedAt;
        var duration = request.DurationMinutes ?? current.DurationMinutes;
        var source = SourceAfter(request.Source, current.Source);
        var externalId = request.ExternalId is null ? current.ExternalId : ExternalIdOf(request.ExternalId);
        ValidateExternalId(externalId);
        var fieldsChanged = changes.Count > 0 || started != current.StartedAt || duration != current.DurationMinutes || source != current.Source || externalId != current.ExternalId;
        if (!fieldsChanged)
        {
            return;
        }

        if (externalId is not null && externalId != current.ExternalId)
        {
            await connection.ExecuteAsync(new CommandDefinition(LockProjectSql, new { projectId = current.ProjectId }, transaction, cancellationToken: cancellationToken));
            await RequireExternalIdFreeAsync(connection, transaction, current.ProjectId, current.Id, externalId, UpdateAction, cancellationToken);
        }

        var revision = current.Revision + 1;
        var actor = currentUser.Id;
        await connection.ExecuteAsync(new CommandDefinition(UpdateWorkItemSql, new { id = current.Id, title = newTitle, revision, actor, at }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            UpdateMeetingSql,
            new
            {
                id = current.Id,
                startedAt = started,
                duration,
                source,
                externalId,
                summary = summaryEdited ? NullIfEmpty(request.Summary!) : NullIfEmpty(current.Summary),
                transcript = transcriptEdited ? NullIfEmpty(request.Transcript!) : NullIfEmpty(current.Transcript),
                transcriptEditedAt = transcriptEdited ? at : (DateTimeOffset?)null,
                transcriptEditedBy = transcriptEdited ? actor : (Guid?)null,
            },
            transaction, cancellationToken: cancellationToken));
        if (changes.Count > 0)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                InsertEditRevisionSql,
                new { id = current.Id, revision, actor, at, agentName = AgentStamp.Of(currentAgent), changes = JsonSerializer.Serialize(changes, PersistedJson.Options) },
                transaction, cancellationToken: cancellationToken));
        }
    }

    // Sets or clears user_id by position; name_text never changes. Returns the members an attendee newly resolved to, and one history
    // change per attendee whose member changed: "Attendee 1", "T. Okafor" to "Tom Okafor (member)" (a member shows as "<name> (member)").
    private static async Task<(IReadOnlyList<Guid> Resolved, IReadOnlyList<FieldChange> Changes)> ApplyAttendeesAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, LockedMeeting current, IReadOnlyList<MeetingAttendeeChange>? changes, CancellationToken cancellationToken)
    {
        if (changes is not { Count: > 0 })
        {
            return ([], []);
        }

        var existing = (await connection.QueryAsync<StoredAttendee>(new CommandDefinition(AttendeesSql, new { id = current.Id }, transaction, cancellationToken: cancellationToken))).ToDictionary(a => a.Position);
        var unknown = changes.Where(c => !existing.ContainsKey(c.Position)).ToList();
        if (unknown.Count > 0)
        {
            throw ApiException.Validation($"This meeting has no attendee at position {unknown[0].Position}.", "attendees");
        }

        var wanted = changes.Select(c => c.MemberId).OfType<Guid>().Distinct().ToArray();
        var members = wanted.Length == 0
            ? []
            : (await connection.QueryAsync<Guid>(new CommandDefinition(MembersSql, new { current.ProjectId, ids = wanted }, transaction, cancellationToken: cancellationToken))).ToHashSet();
        if (wanted.Any(id => !members.Contains(id)))
        {
            throw ApiException.Validation("An attendee can only be resolved to a member of this project.", "attendees");
        }

        var names = wanted.Length == 0
            ? []
            : (await connection.QueryAsync<(Guid Id, string Name)>(new CommandDefinition(MemberNamesSql, new { ids = wanted }, transaction, cancellationToken: cancellationToken))).ToDictionary(n => n.Id, n => n.Name);
        var history = new List<FieldChange>();
        foreach (var change in changes)
        {
            await connection.ExecuteAsync(new CommandDefinition(SetAttendeeSql, new { id = current.Id, position = change.Position, memberId = change.MemberId }, transaction, cancellationToken: cancellationToken));
            var before = existing[change.Position];
            if (before.MemberId != change.MemberId)
            {
                var from = before.MemberName is null ? before.Name : $"{before.MemberName} (member)";
                var to = change.MemberId is { } id ? $"{names[id]} (member)" : before.Name;
                history.Add(new FieldChange(
                    $"Attendee {change.Position}", JsonSerializer.SerializeToElement(before.MemberId, PersistedJson.Options),
                    JsonSerializer.SerializeToElement(change.MemberId, PersistedJson.Options), from, to));
            }
        }

        return ([.. changes.Where(c => c.MemberId is not null && existing[c.Position].MemberId is null).Select(c => c.MemberId!.Value)], history);
    }

    // A meeting given a source, or a new one: provider is the stored value (plaud, scribeworks or other), never free text.
    private void TrackSourceSet(Guid projectId, string action, string stored)
        => Track(UsageEventNames.MeetingSourceSet, projectId, action, new Dictionary<string, object> { [UsageProps.Provider] = stored });

    private void TrackEdits(Guid projectId, UpdateMeetingRequest request, LockedMeeting current, int attendeesResolved)
    {
        var textEdited = (request.Transcript is { } transcript && transcript != current.Transcript)
            || (request.Summary is { } summary && summary != current.Summary);
        if (textEdited)
        {
            Track(UsageEventNames.MeetingTranscriptEdited, projectId, UpdateAction);
        }

        if (request.Source is not null && SourceAfter(request.Source, current.Source) is { } source && source != current.Source)
        {
            TrackSourceSet(projectId, UpdateAction, source);
        }

        for (var resolved = 0; resolved < attendeesResolved; resolved++)
        {
            Track(UsageEventNames.MeetingAttendeeResolved, projectId, UpdateAction);
        }
    }

    private const string AddAction = "add";
    private const string UpdateAction = "update";

    // The tool or API action that made the event: add_meeting or Meetings.Add, update_meeting or Meetings.Update.
    private void Track(string name, Guid projectId, string action, Dictionary<string, object>? properties = null)
    {
        var viaAgent = AgentStamp.Of(currentAgent) is not null;
        var apiAction = action == AddAction ? "Add" : "Update";
        usage.Track(new UsageEvent(
            name, viaAgent ? UsageSurface.Mcp : UsageSurface.Web, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            viaAgent ? $"tool:{action}_meeting" : $"api:Meetings.{apiAction}", time.GetUtcNow(), properties ?? []));
    }

    private static FieldChange Edited(string field)
    {
        var none = JsonSerializer.SerializeToElement<string?>(null, PersistedJson.Options);
        return new FieldChange(field, none, none, null, EditedLabel);
    }

    private static string? NullIfEmpty(string text) => text.Length == 0 ? null : text;

    // As stored. A blank source clears it (the dialog's None); null leaves it as it is; anything else is a MeetingSource value in any case.
    private static string? SourceAfter(string? requested, string? current)
    {
        if (requested is null)
        {
            return current;
        }

        return MeetingSources.Parse(requested) is { } source ? MeetingSources.ToStored(source) : null;
    }

    private sealed record LockedMeeting(Guid Id, Guid ProjectId, int Revision, string Title, DateTimeOffset StartedAt, int? DurationMinutes, string? Source, string? ExternalId, string Summary, string Transcript);

    private sealed record StoredAttendee(int Position, Guid? MemberId, string Name, string? MemberName);
}
