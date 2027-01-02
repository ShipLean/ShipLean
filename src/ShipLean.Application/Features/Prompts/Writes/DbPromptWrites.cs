using Dapper;
using Npgsql;
using ShipLean.Application.Features.Prompts.Updates;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Prompts.Writes;

// C6 over C7's tables. Every call is one transaction holding the project's project_prompt row for the prompt, so two writes can't take the same
// version number. Nothing is deleted: a version stays, and "use built-in" only moves the pointer. Callers check access first (Admin).
// Every save stamps agent_name with the acting agent (null on the web); source mcp is only for an agent.
public sealed class DbPromptWrites(NpgsqlDataSource dataSource, IBuiltInPrompts builtIns, ICurrentUser currentUser, ICurrentAgent currentAgent, IUsageScope usage, TimeProvider clock) : IPromptWrites
{
    private sealed record VersionRow(Guid Id, string BaseHash);

    private sealed record Pointer(Guid? InUseId, string? KeptHash);

    private sealed record InUse(int Number, string Text, string Files, string BaseHash);

    private sealed record State(Guid? InUseId, int? InUseNumber, string? InUseText, IReadOnlyList<PromptFile>? InUseFiles, string? InUseBaseHash, string? KeptHash);

    public async Task<PromptSavedDto> SaveAsync(Guid projectId, PromptKey key, PromptSaveDto save, PromptBase? expected = null, CancellationToken cancellationToken = default)
    {
        if (save.Source == PromptVersionSource.Migrated)
        {
            throw ApiException.Validation("A version can't be saved as migrated.", "source");
        }

        var agentName = AgentStamp.Of(currentAgent);
        if (save.Source == PromptVersionSource.Mcp && agentName is null)
        {
            throw ApiException.Validation("Source mcp is only for agents.", "source");
        }

        var note = PromptTextRules.Note(save.Note);
        var text = PromptTextRules.Text(save.Text);
        var sent = save.Files is null ? null : PromptFileRules.Check(save.Files);
        var isUpdate = save.Source == PromptVersionSource.BuiltInUpdate;

        var wire = PromptKeys.ToWire(key);
        var current = builtIns.Hash(key);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var state = await LockAsync(connection, transaction, projectId, wire, cancellationToken);
        // A page opened before saves named their base can't say which built-in its update was reviewed against.
        if (isUpdate && (expected is null || save.BuiltIn is null))
        {
            throw ApiException.Conflict("Reload the page, then apply the update again.");
        }

        // Stale before unchanged: a save racing another writer who saved the same text is reported as stale.
        PromptTextRules.Expected(expected, state.InUseNumber, PromptVersionRef.OfBuiltIn(current).ToString(), fromPage: save.BasedOn is not null);
        var builtInText = PromptTextRules.Normalised(builtIns.Text(key));
        var builtInFiles = PromptFileRules.Normalised(builtIns.Files(key));
        var inUseFiles = state.InUseFiles ?? builtInFiles;
        if (isUpdate && sent is null && (inUseFiles.Count > 0 || builtInFiles.Count > 0))
        {
            throw ApiException.Validation("Send the prompt's files with the update.", "files");
        }

        // An applied update takes the built-in in by itself, so the tick and the started-from version mean nothing to it.
        var ticked = !isUpdate && PromptTextRules.TookIn(save.TookInBuiltIn, PromptVersionRef.OfBuiltIn(current).ToString(), fromPage: save.BasedOn is not null);
        // The base of the version the text started from: the one in use, else the one the caller names (D7), else the built-in itself.
        var startedFrom = state.InUseBaseHash;
        if (!isUpdate && state.InUseId is null && save.FromVersion is { } from)
        {
            startedFrom = (await VersionAsync(connection, transaction, projectId, wire, from, cancellationToken)).BaseHash;
        }

        var files = sent ?? inUseFiles;
        if (!PromptTextRules.MayChangeNothing(ticked, state.InUseBaseHash, state.KeptHash, current))
        {
            PromptTextRules.Changed(text, files, state.InUseText ?? builtInText, inUseFiles);
        }

        var baseHash = isUpdate || ticked ? current : startedFrom ?? current;
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO prompt_built_in (prompt, hash, text, files, first_seen_at) VALUES (@wire, @current, @builtInText, @builtInFiles::jsonb, @now) ON CONFLICT DO NOTHING",
            new { wire, current, builtInText, builtInFiles = PromptFileRules.ToJson(builtInFiles), now = clock.GetUtcNow().UtcDateTime },
            transaction, cancellationToken: cancellationToken));
        var versionId = Guid.NewGuid();
        var number = await connection.QuerySingleAsync<int>(new CommandDefinition(
            """
            INSERT INTO prompt_version (id, project_id, prompt, number, text, files, base_hash, note, source, agent_name, created_by, created_at)
            SELECT @versionId, @projectId, @wire, COALESCE(MAX(number), 0) + 1, @text, @files::jsonb, @baseHash, @note, @source, @agentName, @by, @now
            FROM prompt_version WHERE project_id = @projectId AND prompt = @wire
            RETURNING number
            """,
            new { versionId, projectId, wire, text, files = PromptFileRules.ToJson(files), baseHash, note, source = PromptKeys.ToWire(save.Source), agentName, by = currentUser.Id, now = clock.GetUtcNow().UtcDateTime },
            transaction, cancellationToken: cancellationToken));
        await SetPointerAsync(connection, transaction, projectId, wire, versionId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        usage.AddProperty(UsageProps.HasFiles, files.Count > 0);
        if (!isUpdate && startedFrom is not null && PromptWaitingRule.IsBehind(startedFrom, state.KeptHash, current))
        {
            usage.AddProperty(UsageProps.TookIn, ticked);
        }

        return new PromptSavedDto(key, StatusFor(baseHash, state.KeptHash, current), number);
    }

    public async Task<PromptSavedDto> UseBuiltInAsync(Guid projectId, PromptKey key, CancellationToken cancellationToken = default)
    {
        var wire = PromptKeys.ToWire(key);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var state = await LockAsync(connection, transaction, projectId, wire, cancellationToken);
        if (state.InUseId is null)
        {
            throw ApiException.Conflict("This prompt already uses the built-in.");
        }

        await SetPointerAsync(connection, transaction, projectId, wire, null, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PromptSavedDto(key, PromptStatus.UsingBuiltIn, null);
    }

    public async Task<PromptSavedDto> UseVersionAsync(Guid projectId, PromptKey key, int number, CancellationToken cancellationToken = default)
    {
        var wire = PromptKeys.ToWire(key);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var state = await LockAsync(connection, transaction, projectId, wire, cancellationToken);
        var version = await VersionAsync(connection, transaction, projectId, wire, number, cancellationToken);
        await SetPointerAsync(connection, transaction, projectId, wire, version.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PromptSavedDto(key, StatusFor(version.BaseHash, state.KeptHash, builtIns.Hash(key)), number);
    }

    public async Task<PromptSavedDto> KeepMineAsync(Guid projectId, PromptKey key, string? builtIn = null, CancellationToken cancellationToken = default)
    {
        var wire = PromptKeys.ToWire(key);
        var current = builtIns.Hash(key);
        if (builtIn is not null)
        {
            PromptTextRules.CurrentBuiltIn(builtIn, PromptVersionRef.OfBuiltIn(current).ToString(), "builtIn", fromPage: false);
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var state = await LockAsync(connection, transaction, projectId, wire, cancellationToken);
        if (state.InUseBaseHash is null || !PromptWaitingRule.IsBehind(state.InUseBaseHash, state.KeptHash, current))
        {
            throw ApiException.Conflict("There is no built-in change to keep.");
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE project_prompt SET kept_built_in_hash = @current, updated_by = @by, updated_at = @now WHERE project_id = @projectId AND prompt = @wire",
            new { current, by = currentUser.Id, now = clock.GetUtcNow().UtcDateTime, projectId, wire }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return new PromptSavedDto(key, PromptStatus.Custom, state.InUseNumber);
    }

    private static PromptStatus StatusFor(string baseHash, string? keptHash, string current)
        => PromptWaitingRule.IsBehind(baseHash, keptHash, current) ? PromptStatus.BuiltInUpdated : PromptStatus.Custom;

    private static async Task<VersionRow> VersionAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid projectId, string wire, int number, CancellationToken cancellationToken)
        => await connection.QuerySingleOrDefaultAsync<VersionRow>(new CommandDefinition(
            "SELECT id, base_hash AS BaseHash FROM prompt_version WHERE project_id = @projectId AND prompt = @wire AND number = @number",
            new { projectId, wire, number }, transaction, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("There is no such version of this prompt.");

    // Makes sure the project's row exists, then holds it for the rest of the transaction.
    private async Task<State> LockAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid projectId, string wire, CancellationToken cancellationToken)
    {
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO project_prompt (project_id, prompt, updated_at) VALUES (@projectId, @wire, @now) ON CONFLICT DO NOTHING",
            new { projectId, wire, now = clock.GetUtcNow().UtcDateTime }, transaction, cancellationToken: cancellationToken));
        // Lock the pointer row alone, then read the version in a second statement: a join under FOR UPDATE returns nulls for the joined columns when the lock waited.
        var pointer = await connection.QuerySingleAsync<Pointer>(new CommandDefinition(
            "SELECT in_use_version_id AS InUseId, kept_built_in_hash AS KeptHash FROM project_prompt WHERE project_id = @projectId AND prompt = @wire FOR UPDATE",
            new { projectId, wire }, transaction, cancellationToken: cancellationToken));
        if (pointer.InUseId is null)
        {
            return new State(null, null, null, null, null, pointer.KeptHash);
        }

        var version = await connection.QuerySingleAsync<InUse>(new CommandDefinition(
            "SELECT number AS Number, text AS Text, files::text AS Files, base_hash AS BaseHash FROM prompt_version WHERE id = @id",
            new { id = pointer.InUseId }, transaction, cancellationToken: cancellationToken));
        return new State(pointer.InUseId, version.Number, version.Text, PromptFileRules.FromJson(version.Files), version.BaseHash, pointer.KeptHash);
    }

    private async Task SetPointerAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid projectId, string wire, Guid? versionId, CancellationToken cancellationToken)
        => await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE project_prompt
            SET in_use_version_id = @versionId, updated_by = @by, updated_at = @now
            WHERE project_id = @projectId AND prompt = @wire
            """,
            new { versionId, by = currentUser.Id, now = clock.GetUtcNow().UtcDateTime, projectId, wire }, transaction, cancellationToken: cancellationToken));
}
