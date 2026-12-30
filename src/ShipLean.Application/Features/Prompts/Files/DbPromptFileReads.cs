using Dapper;
using Npgsql;
using ShipLean.Application.Features.Prompts.Writes;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Files;

// Opens one file of the version an agent was given. Old versions and old built-ins still open, so a save or a deploy in the middle of a
// run changes nothing for that agent. The caller has already checked access to projectId.
public sealed class DbPromptFileReads(NpgsqlDataSource dataSource, IBuiltInPrompts builtIns) : IPromptFileReads
{
    public async Task<(PromptFile File, string BuiltInHash)> OpenAsync(
        Guid? projectId, PromptKey key, PromptVersionRef versionRef, string name, CancellationToken cancellationToken = default)
    {
        var prompt = PromptKeys.ToWire(key);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        if (versionRef.Version is { } number)
        {
            var files = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
                "SELECT files::text FROM prompt_version WHERE project_id = @projectId AND prompt = @prompt AND number = @number",
                new { projectId, prompt, number }, cancellationToken: cancellationToken))
                ?? throw ApiException.NotFound($"There is no version {number} of {prompt}.", "version");
            return (Find(files, name), builtIns.Hash(key));
        }

        // Two rows are enough to know the start doesn't name one built-in.
        var matches = (await connection.QueryAsync<BuiltInRow>(new CommandDefinition(
            "SELECT hash, files::text AS Files FROM prompt_built_in WHERE prompt = @prompt AND starts_with(hash, @start) LIMIT 2",
            new { prompt, start = versionRef.BuiltIn ?? builtIns.Hash(key) }, cancellationToken: cancellationToken))).ToList();
        return matches switch
        {
            [] => throw ApiException.NotFound($"There is no {versionRef} of {prompt}.", "version"),
            [var only] => (Find(only.Files, name), only.Hash),
            _ => throw ApiException.Validation($"{versionRef} fits more than one built-in of {prompt}. Get the prompt again.", "version"),
        };
    }

    private static PromptFile Find(string json, string name)
    {
        var files = PromptFileRules.FromJson(json);
        return files.FirstOrDefault(file => string.Equals(file.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw ApiException.NotFound(
                files.Count == 0
                    ? "This version has no files."
                    : $"There is no file \"{name}\" in this version. Its files: {string.Join(", ", files.Select(file => file.Name))}.",
                "name");
    }

    private sealed record BuiltInRow(string Hash, string Files);
}
