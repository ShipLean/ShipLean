using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

// What the meeting endpoints do: the access check first, then the Meetings gate, then the body check, then the store.
[RegisterPerRequest]
public sealed class MeetingEndpoints(IProjectAccess access, IMeetingsGate gate, IMeetingStore store, NpgsqlDataSource dataSource)
{
    private const string ProjectOfKeySql = "SELECT w.id FROM meeting m JOIN work_item w ON w.id = m.work_item_id WHERE w.key = @key";

    public async Task<MeetingListDto> ListAsync(Guid projectId, MeetingFilter filter, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return await store.ListAsync(projectId, filter, cancellationToken);
    }

    public async Task<AddMeetingResultDto> AddAsync(Guid projectId, AddMeetingRequest request, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw ApiException.Validation("A meeting needs a title.", "title");
        }

        if (request.StartedAt == default)
        {
            throw ApiException.Validation("A meeting needs a start time.", "startedAt");
        }

        return await store.AddAsync(projectId, request, cancellationToken);
    }

    public async Task<MeetingDto> GetAsync(string key, bool includeTranscript, CancellationToken cancellationToken)
    {
        await RequireKeyAsync(key, cancellationToken);
        return await store.GetAsync(key, includeTranscript, cancellationToken);
    }

    public async Task<MeetingDto> UpdateAsync(string key, UpdateMeetingRequest request, CancellationToken cancellationToken)
    {
        await RequireKeyAsync(key, cancellationToken);
        if (request.Title is { } title && string.IsNullOrWhiteSpace(title))
        {
            throw ApiException.Validation("A meeting needs a title.", "title");
        }

        return await store.UpdateAsync(key, request, cancellationToken);
    }

    private async Task RequireAsync(Guid projectId, ProjectRole role, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, role, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }

    // An unknown key and a key that is not a meeting are both not_found, as is a meeting in a project the caller is not in.
    private async Task RequireKeyAsync(string key, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var id = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(ProjectOfKeySql, new { key }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Meeting not found.");
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, id, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }
}
