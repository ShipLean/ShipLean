using Dapper;
using Npgsql;
using ShipLean.Application.Features.Meetings;
using ShipLean.Contracts.Meetings;

namespace ShipLean.TestSupport.Builders;

// Arranges one meeting with parameterised SQL for API and browser tests: its hidden work item (the project's next key, in its one
// Recorded state), the meeting row, attendees, optional related links to existing work items, and optionally the Removed state.
// Defaults: title "Arranged meeting", started 2026-10-19 09:10 UTC, no transcript, summary, attendees or links.
public sealed class MeetingBuilder(Guid projectId)
{
    private readonly List<(string Name, Guid? UserId)> _attendees = [];
    private readonly List<(Guid Other, bool MeetingIsSource)> _links = [];
    private string _title = "Arranged meeting";
    private DateTimeOffset _startedAt = new(2026, 10, 19, 9, 10, 0, TimeSpan.Zero);
    private int? _durationMinutes;
    private string? _source;
    private string? _externalId;
    private string? _transcript;
    private string? _summary;
    private bool _removed;

    public MeetingBuilder WithTitle(string title)
    {
        _title = title;
        return this;
    }

    public MeetingBuilder StartedAt(DateTimeOffset startedAt)
    {
        _startedAt = startedAt;
        return this;
    }

    public MeetingBuilder WithDuration(int minutes)
    {
        _durationMinutes = minutes;
        return this;
    }

    public MeetingBuilder WithExternalId(string externalId)
    {
        _externalId = externalId;
        return this;
    }

    public MeetingBuilder WithSource(MeetingSource source)
    {
        _source = MeetingSources.ToStored(source);
        return this;
    }

    public MeetingBuilder WithTranscript(string transcript)
    {
        _transcript = transcript;
        return this;
    }

    public MeetingBuilder WithSummary(string summary)
    {
        _summary = summary;
        return this;
    }

    // An attendee as transcribed; a user id makes the attendee a project member.
    public MeetingBuilder WithAttendee(string name, Guid? userId = null)
    {
        _attendees.Add((name, userId));
        return this;
    }

    // A related link with the meeting as its source (the default) or as its target.
    public MeetingBuilder LinkedTo(Guid workItemId, bool meetingIsSource = true)
    {
        _links.Add((workItemId, meetingIsSource));
        return this;
    }

    // Puts the meeting in a Removed state (added to the project for the meeting type when it has none), so no read shows it.
    public MeetingBuilder Removed()
    {
        _removed = true;
        return this;
    }

    public async Task<(Guid Id, string Key)> InsertAsync(NpgsqlConnection connection)
    {
        var builder = new WorkItemBuilder(projectId).WithType("meeting").WithTitle(_title).WithCreatedAt(_startedAt);
        if (_removed)
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO state (id, project_id, type, name, category, sort_order)
                SELECT gen_random_uuid(), @projectId, 'meeting', 'Removed', 'removed', 2
                WHERE NOT EXISTS (SELECT 1 FROM state WHERE project_id = @projectId AND type = 'meeting' AND name = 'Removed')
                """,
                new { projectId });
            builder.WithStateNamed("Removed");
        }

        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync(
            "INSERT INTO meeting (work_item_id, started_at, duration_minutes, source, external_id, transcript, summary) VALUES (@id, @startedAt, @durationMinutes, @source, @externalId, @transcript, @summary)",
            new { id, startedAt = _startedAt.ToUniversalTime(), durationMinutes = _durationMinutes, source = _source, externalId = _externalId, transcript = _transcript, summary = _summary });
        for (var i = 0; i < _attendees.Count; i++)
        {
            await connection.ExecuteAsync(
                "INSERT INTO meeting_attendee (id, work_item_id, sort_order, name_text, user_id) VALUES (gen_random_uuid(), @id, @sortOrder, @name, @userId)",
                new { id, sortOrder = i + 1, name = _attendees[i].Name, userId = _attendees[i].UserId });
        }

        foreach (var (other, meetingIsSource) in _links)
        {
            await connection.ExecuteAsync(
                "INSERT INTO work_item_link (id, source_id, target_id, link_type) VALUES (gen_random_uuid(), @source, @target, 'related')",
                new { source = meetingIsSource ? id : other, target = meetingIsSource ? other : id });
        }

        return (id, await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }
}
