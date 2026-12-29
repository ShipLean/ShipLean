using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Core;

namespace ShipLean.Application.Features.AgentDispatch.Runs;

// Every agent session on the install, for an instance admin who has to find out what a run did: work items, proposals, demos, designs and
// rituals in one list. The list shows a run of a project the admin is not in without its subject or its text, and opening a run needs
// membership of its project, as everywhere else.
public sealed class AgentRuns(
    NpgsqlDataSource dataSource, IProjectAccess access, ICurrentUser currentUser, AgentPanelReader panel, TimeProvider time, IViewerZone viewerZone)
{
    public const int PageSize = 50;

    private const int MaxWordsLength = 200;

    private static readonly string[] Modes = [.. Enum.GetValues<AgentSessionMode>().Select(AgentSessionModes.ToWire)];

    private static readonly string[] States =
    [
        AgentSessionStates.Submitted, AgentSessionStates.Working, AgentSessionStates.InputRequired, AgentSessionStates.Completed,
        AgentSessionStates.Failed, AgentSessionStates.Canceled, AgentSessionStates.Stale,
    ];

    public async Task<AgentRunsDto> ListAsync(AgentRunsFilter filter, CancellationToken cancellationToken)
    {
        await access.RequireInstanceAdminAsync(cancellationToken);
        Validate(filter);

        var arguments = new
        {
            viewerId = currentUser.Id,
            connectionId = filter.ConnectionId,
            mode = filter.Mode,
            state = filter.State,
            patterns = Patterns(filter.Words),
            before = filter.Before,
            take = PageSize + 1,
        };
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var total = await connection.QuerySingleAsync<int>(new CommandDefinition(AgentRunSql.Total, arguments, cancellationToken: cancellationToken));
        var rows = (await connection.QueryAsync<AgentRunRow>(new CommandDefinition(AgentRunSql.Page, arguments, cancellationToken: cancellationToken))).ToList();

        var (now, zone) = (time.GetUtcNow(), viewerZone.Zone);
        var page = rows.Take(PageSize).ToList();
        return new AgentRunsDto([.. page.Select(row => ToDto(row, now, zone))], total, rows.Count > PageSize ? page[^1].Id : null);
    }

    public async Task<AgentSessionDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await access.RequireInstanceAdminAsync(cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var projectId = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(AgentRunSql.ProjectOf, new { id }, cancellationToken: cancellationToken))
            ?? throw NotFound();
        var role = await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return await panel.SessionAsync(id, role, cancellationToken) ?? throw NotFound();
    }

    private static void Validate(AgentRunsFilter filter)
    {
        if (filter.Words is { Length: > MaxWordsLength })
        {
            throw ApiException.Validation("Search for at most 200 characters.", "words");
        }

        if (filter.Mode is { } mode && !Modes.Contains(mode))
        {
            throw ApiException.Validation("That is not a kind of agent run.", "mode");
        }

        if (filter.State is { } state && !States.Contains(state))
        {
            throw ApiException.Validation("That is not a state of an agent run.", "state");
        }
    }

    // One ILIKE pattern a word; ILIKE treats backslash, percent and underscore as pattern characters.
    private static string[] Patterns(string? words) =>
    [
        .. (words ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(word =>
            $"%{word.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%"),
    ];

    private static AgentRunDto ToDto(AgentRunRow row, DateTimeOffset now, TimeZoneInfo zone)
    {
        ProjectRole? role = row.Role is null ? null : Enum.Parse<ProjectRole>(row.Role, ignoreCase: true);
        return new AgentRunDto(
            row.Id,
            row.Mode,
            row.State,
            row.ConnectionName,
            row.ProjectKey,
            role is null ? null : new AgentRunSubjectDto(row.Title, row.ItemKey, row.DesignName, row.RitualId, row.RitualRunId),
            row.StartedByName,
            DisplayDate.DayClock(row.StartedAt, zone),
            row.EndedAt is { } ended ? DisplayDate.Took(ended - row.StartedAt) : null,
            role is { } viewer ? Text(row, viewer, now, zone) : null);
    }

    // Why it ended, as far as the viewer may know; a live run says when it last did something, which is what tells a stuck one apart.
    private static string? Text(AgentRunRow row, ProjectRole viewer, DateTimeOffset now, TimeZoneInfo zone)
        => row.State is AgentSessionStates.Submitted or AgentSessionStates.Working or AgentSessionStates.InputRequired
            ? $"Last activity {DisplayDate.Relative(row.LastActivityAt, now, zone)}"
            : AgentSessionVisibility.Apply(row.EndReason ?? AgentEndReasons.Unknown, row.EndDetail, null, viewer).EndText;

    private static ApiException NotFound() => ApiException.NotFound("Run not found.");
}
