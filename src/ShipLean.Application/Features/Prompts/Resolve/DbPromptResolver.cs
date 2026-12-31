using Dapper;
using Npgsql;
using ShipLean.Application.Features.Prompts.Files;
using ShipLean.Application.Features.Prompts.Sections;
using ShipLean.Application.Features.Prompts.Writes;
using ShipLean.Contracts;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Resolve;

public sealed class DbPromptResolver(
    NpgsqlDataSource dataSource,
    IBuiltInPrompts builtIns,
    ICurrentRequest currentRequest,
    IConnectedAgent connectedAgent,
    ICurrentUser currentUser,
    IPromptServingLog servingLog,
    TimeProvider time) : IPromptResolver
{
    public async Task<ResolvedPrompt> ResolveAsync(PromptRequest request, CancellationToken cancellationToken = default)
    {
        // Off a request there is no current user (reading it throws) and the connected agent is "other".
        var connected = request.Agent is null ? connectedAgent.Current : null;
        var agent = request.Agent ?? connected!.Id;
        var userId = request.UserId ?? (currentRequest.Exists ? currentUser.Id : (Guid?)null);
        var hash = builtIns.Hash(request.Key);

        if (request.ProjectId is not { } projectId)
        {
            var builtInBlock = FilesBlock(request, agent, null, PromptVersionRef.OfBuiltIn(hash), builtIns.Files(request.Key));
            return new ResolvedPrompt(request.Key, AgentSections.Filter(builtIns.Text(request.Key), agent), null, agent, hash, builtInBlock);
        }

        // Read on every call, never cached: a save reaches the next call.
        // One row for a project, with no version when it uses the built-in.
        Served? served;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            served = await connection.QuerySingleOrDefaultAsync<Served>(new CommandDefinition(
                """
                SELECT p.key AS ProjectKey, pv.number AS Number, pv.text AS Text, pv.files::text AS Files
                FROM project p
                LEFT JOIN project_prompt pp ON pp.project_id = p.id AND pp.prompt = @prompt
                LEFT JOIN prompt_version pv ON pv.id = pp.in_use_version_id AND pv.project_id = pp.project_id AND pv.prompt = pp.prompt
                WHERE p.id = @projectId
                """,
                new { projectId, prompt = PromptKeys.ToWire(request.Key) }, cancellationToken: cancellationToken));
        }

        var text = AgentSections.Filter(served?.Text ?? builtIns.Text(request.Key), agent);
        var files = served?.Files is { } stored ? PromptFileRules.FromJson(stored) : builtIns.Files(request.Key);
        var version = served?.Number is { } number ? PromptVersionRef.OfVersion(number) : PromptVersionRef.OfBuiltIn(hash);
        await servingLog.RecordAsync(
            new PromptServing(projectId, request.Key, served?.Number, hash, agent, connected?.Raw, connected is null ? null : CamelCase(connected.Source), request.ItemKey, userId, time.GetUtcNow(), File: null),
            cancellationToken);
        return new ResolvedPrompt(request.Key, text, served?.Number, agent, hash, FilesBlock(request, agent, served?.ProjectKey, version, files));
    }

    private static string CamelCase(AgentSignalSource source) => char.ToLowerInvariant(source.ToString()[0]) + source.ToString()[1..];

    // The list names an agent only when the caller did, so prompt_file filters a file for the same agent as the text.
    private static string FilesBlock(PromptRequest request, string agent, string? projectKey, PromptVersionRef version, IReadOnlyList<PromptFile> files)
        => request.InlineFiles
            ? PromptFilesBlock.Inline(files, agent)
            : PromptFilesBlock.List(projectKey, request.Key, version, request.ItemKey, request.Agent, files);

    private sealed record Served(string ProjectKey, int? Number, string? Text, string? Files);
}
