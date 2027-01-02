using System.Text;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Prompts.Files;
using ShipLean.Application.Features.Prompts.Updates;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Writes;

// C3: what save_prompt would write, without writing. The rules are the save's (PromptTextRules) in the save's order: note (only its
// 200-character limit; a blank note is allowed, D20), text, expected, the ticked built-in, then "Nothing changed". It reads the version in use without the lock; the save checks `expected` again under the lock.
public sealed class DbPromptSavePreview(NpgsqlDataSource dataSource, IBuiltInPrompts builtIns) : IPromptSavePreview
{
    private sealed record Current(int? InUseNumber, string? InUseText, string? InUseFiles, string? InUseBaseHash, string? KeptHash, int MaxNumber);

    private sealed record InUse(int? Number, string Text, IReadOnlyList<PromptFile> Files, string? BaseHash, string? KeptHash, int MaxNumber);

    public async Task<PromptSavePreviewDto> PreviewAsync(
        Guid projectId, PromptKey key, string text, string note, PromptBase expected, IReadOnlyList<PromptFile>? files = null,
        string? tookInBuiltIn = null, CancellationToken cancellationToken = default)
    {
        PromptTextRules.Note(note);
        var normalised = PromptTextRules.Text(text);
        var sent = files is null ? null : PromptFileRules.Check(files);

        var current = await InUseAsync(projectId, key, cancellationToken);
        var currentHash = builtIns.Hash(key);
        var currentRef = PromptVersionRef.OfBuiltIn(currentHash).ToString();
        PromptTextRules.Expected(expected, current.Number, currentRef, fromPage: false);
        var ticked = PromptTextRules.TookIn(tookInBuiltIn, currentRef, fromPage: false);
        var next = sent ?? current.Files;
        if (!PromptTextRules.MayChangeNothing(ticked, current.BaseHash, current.KeptHash, currentHash))
        {
            PromptTextRules.Changed(normalised, next, current.Text, current.Files);
        }

        return new PromptSavePreviewDto(
            key, current.Number, current.MaxNumber + 1, PromptDiff.Patch(current.Text, normalised), Encoding.UTF8.GetByteCount(normalised),
            Warnings(key, normalised, next), PromptFileDiff.Changes(current.Files, next));
    }

    public async Task<PromptSaveContent> MergeAsync(
        Guid projectId, PromptKey key, string? text, IReadOnlyList<PromptFile>? files, IReadOnlyList<string>? removeFiles, PromptBase expected,
        CancellationToken cancellationToken = default)
    {
        var sent = PromptFileRules.Check(files ?? []);
        var current = await InUseAsync(projectId, key, cancellationToken);
        PromptTextRules.Expected(expected, current.Number);

        var replaced = sent.ToDictionary(file => file.Name, StringComparer.OrdinalIgnoreCase);
        var kept = current.Files.Select(file => file.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in removeFiles ?? [])
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw ApiException.Validation("remove_files has an empty name. Give the name of each file to remove.", "remove_files");
            }

            if (replaced.ContainsKey(name))
            {
                throw ApiException.Validation($"{name} is in both files and remove_files.", "remove_files");
            }

            if (!kept.Contains(name))
            {
                throw ApiException.Validation($"There is no file called {name} to remove.", "remove_files");
            }

            removed.Add(name);
        }

        IReadOnlyList<PromptFile> merged =
        [
            .. current.Files.Where(file => !removed.Contains(file.Name)).Select(file => replaced.GetValueOrDefault(file.Name, file)),
            .. sent.Where(file => !kept.Contains(file.Name)),
        ];
        return new PromptSaveContent(text ?? current.Text, PromptFileRules.Check(merged));
    }

    public IReadOnlyList<PromptWarningDto> Warnings(PromptKey key, string text, IReadOnlyList<PromptFile>? files = null)
        => PromptWarnings.Of(text, builtIns.Facts(key).Placeholders, files);

    // The version in use, or the built-in when there is none.
    private async Task<InUse> InUseAsync(Guid projectId, PromptKey key, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var current = await connection.QuerySingleAsync<Current>(new CommandDefinition(
            """
            SELECT
                (SELECT v.number FROM project_prompt p JOIN prompt_version v ON v.id = p.in_use_version_id WHERE p.project_id = @projectId AND p.prompt = @wire) AS InUseNumber,
                (SELECT v.text FROM project_prompt p JOIN prompt_version v ON v.id = p.in_use_version_id WHERE p.project_id = @projectId AND p.prompt = @wire) AS InUseText,
                (SELECT v.files::text FROM project_prompt p JOIN prompt_version v ON v.id = p.in_use_version_id WHERE p.project_id = @projectId AND p.prompt = @wire) AS InUseFiles,
                (SELECT v.base_hash FROM project_prompt p JOIN prompt_version v ON v.id = p.in_use_version_id WHERE p.project_id = @projectId AND p.prompt = @wire) AS InUseBaseHash,
                (SELECT kept_built_in_hash FROM project_prompt WHERE project_id = @projectId AND prompt = @wire) AS KeptHash,
                (SELECT COALESCE(MAX(number), 0) FROM prompt_version WHERE project_id = @projectId AND prompt = @wire) AS MaxNumber
            """,
            new { projectId, wire = PromptKeys.ToWire(key) }, cancellationToken: cancellationToken));
        return new InUse(
            current.InUseNumber,
            current.InUseText ?? PromptTextRules.Normalised(builtIns.Text(key)),
            current.InUseFiles is { } json ? PromptFileRules.FromJson(json) : PromptFileRules.Normalised(builtIns.Files(key)),
            current.InUseBaseHash,
            current.KeptHash,
            current.MaxNumber);
    }
}
