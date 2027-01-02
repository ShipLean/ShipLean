using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// A file as save_prompt is sent it. Either may be left out by a caller, which the rules then refuse.
internal sealed record PromptFileArg([property: JsonPropertyName("name")] string? Name, [property: JsonPropertyName("text")] string? Text);

// Saves a new custom version of a project prompt, as the editor's Save does. Without `plan` it previews (the checks, the diff, the warnings)
// and returns a plan; with the plan and the same arguments it saves through IPromptWrites (source mcp, based_on checked under the lock). Admin.
// After a save it also emits the web's prompt.saved on the mcp surface, so the web event counts MCP saves too (C5).
[McpServerToolType]
internal sealed class SavePromptTools(
    ProjectResolver projects,
    IProjectAccess access,
    CaptureSupport support,
    PlanEnvelope envelope,
    IPromptSavePreview previews,
    IPromptWrites writes,
    IPromptReads reads,
    IBuiltInPrompts builtIns,
    ICurrentUser currentUser,
    IUsageEvents events,
    IUsageScope scope,
    TimeProvider time)
{
    private const string PlanKind = "save_prompt";

    [McpServerTool(Name = "save_prompt"), McpScope(McpScopes.Plan, PreviewScope = McpScopes.Read)]
    [Description("Save a new version of a project prompt, with a note saying what changed; agents get it from then on. A prompt has a text and may have files next to it, which the text tells an agent to open. Send only what changes: `text` is the full new text (leave it out to keep it), `files` adds or replaces files by name, each with its full new text, and `remove_files` removes them. Every file you don't name is kept. Read the prompt with prompts first, with `file` for a file you want to change, and pass the version you read as `based_on`. Without `plan` it only previews: the checks, a diff of the text and of each file against the version in use, and warnings such as a missing placeholder. Call again with the same arguments and the `plan` it returned to save. If someone saved in between, the save is refused: read the prompt again. Only a project admin can save, and only when the person you work for asks. When prompts returns an `update` (a newer ShipLean built-in is waiting), saving does not clear it by itself: without `took_in_built_in` the preview warns that the prompt stays flagged. " + PromptArgs.HowToTakeIn)]
    public async Task<CallToolResult> SavePrompt(
        [Description("A prompt's key, such as guide or work.")] string prompt,
        [Description("What you changed and why, at most 200 characters; it may be empty. It shows in the prompt's history.")] string note,
        [Description("The version you read as in use with prompts. A version number such as 3, or \"built-in\".")] JsonElement based_on,
        [Description("The full new text of the prompt, not a diff. Leave it out to keep the text as it is.")] string? text = null,
        [Description("Files to add or replace, each with its name, such as stage.py, and its full text.")] IReadOnlyList<PromptFileArg>? files = null,
        [Description("Names of files to remove.")] IReadOnlyList<string>? remove_files = null,
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("The plan a preview returned. Pass it with the same arguments to save.")] string? plan = null,
        [Description("Pass `update.built_in` from prompts, such as built-in@1a2b3c4d, once this save holds that ShipLean update: the new version then starts from that built-in and the prompt is no longer flagged. With it, a save may change nothing, for an update that was already merged in. " + PromptArgs.HowToTakeIn)] string? took_in_built_in = null,
        CancellationToken cancellationToken = default)
    {
        var started = time.GetTimestamp();
        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Admin, cancellationToken);
        var key = PromptArgs.Key(prompt);
        var basedOn = PromptArgs.Version(based_on, "based_on");
        var wire = PromptKeys.ToWire(key);
        var openUrl = McpOpenUrls.Prompts(await support.BaseUrlAsync(cancellationToken), resolved.Key, wire);
        var builtInHash = builtIns.Hash(key);
        // A missing name or text reads as empty, which the rules then refuse.
        IReadOnlyList<PromptFile>? sent = files is null ? null : [.. files.Select(file => new PromptFile(file?.Name ?? string.Empty, file?.Text ?? string.Empty))];
        var sealedArgs = new SavePromptPlan(
            wire, text is null ? null : PromptHash.Of(text), PromptHash.Of(string.Empty, sent ?? []),
            PromptHash.Of(JsonSerializer.Serialize(remove_files ?? [])), PromptHash.Of(note), basedOn, builtInHash, took_in_built_in);
        var expected = new PromptBase(basedOn, PromptVersionRef.OfBuiltIn(builtInHash).ToString());

        if (plan is not null)
        {
            var previewed = envelope.Open<SavePromptPlan>(PlanKind, plan, resolved.Id);
            if (previewed with { BuiltInHash = builtInHash } != sealedArgs)
            {
                throw ApiException.Validation("The arguments changed since the preview. Preview again.", "plan");
            }

            if (previewed.BuiltInHash != builtInHash)
            {
                throw ApiException.Conflict("The built-in changed since the preview. Read the prompt again with prompts, then preview.");
            }

            CheckTookIn(took_in_built_in, builtInHash);
            var content = await previews.MergeAsync(resolved.Id, key, text, sent, remove_files, expected, cancellationToken);
            var warnings = Lines(previews.Warnings(key, content.Text, content.Files));
            var saved = await writes.SaveAsync(
                resolved.Id, key, new PromptSaveDto(content.Text, note, PromptVersionSource.Mcp, content.Files, TookInBuiltIn: took_in_built_in), expected,
                cancellationToken);
            // From what the save left behind, not from a read before it: someone may have kept the project's text in between.
            if (took_in_built_in is null && saved.Status == PromptStatus.BuiltInUpdated)
            {
                warnings.Add(StaysFlagged("A ShipLean update"));
            }

            var properties = new Dictionary<string, object> { [UsageProps.Prompt] = wire, [UsageProps.HasFiles] = content.Files.Count > 0 };
            // Set by the save only when an update was waiting. The save is committed by now, so a missing property must not fail it.
            foreach (var added in scope.Properties.Where(p => p.Key == UsageProps.TookIn))
            {
                properties[added.Key] = added.Value;
            }

            SelfEmittedUsage.TrackOk(
                events, scope, time, started, UsageEventNames.PromptSaved, currentUser.Id, "tool:save_prompt", resolved.Id, properties, UsageSurface.Mcp);
            var applied = new SavePromptResult(
                resolved.Key, openUrl, true, wire, null, null, null, null, saved.InUseVersion, PromptArgs.Wire(saved.Status), warnings, null, null,
                FileLines(content.Files), null);
            return PlanningReply.Of(applied, $"Saved {wire} v{saved.InUseVersion}; agents get it from now on.{WarningNote(warnings)}");
        }

        CheckTookIn(took_in_built_in, builtInHash);
        var whole = await previews.MergeAsync(resolved.Id, key, text, sent, remove_files, expected, cancellationToken);
        var preview = await previews.PreviewAsync(resolved.Id, key, whole.Text, note, expected, whole.Files, took_in_built_in, cancellationToken);
        var lines = await PreviewWarningsAsync(resolved.Id, key, preview.Warnings, took_in_built_in, cancellationToken);
        var changes = preview.FileChanges.Select(c => new PromptFileChangeLine(c.Name, PromptArgs.Wire(c.Change), c.Patch, c.Added, c.Removed)).ToList();
        var result = new SavePromptResult(
            resolved.Key, openUrl, false, wire, PromptArgs.Label(basedOn), preview.NextVersion, preview.Patch, preview.Bytes, null, null, lines,
            envelope.Seal(PlanKind, resolved.Id, sealedArgs), (int)PlanEnvelope.Lifetime.TotalMinutes, FileLines(whole.Files), changes);
        return PlanningReply.Of(
            result,
            $"Preview: would save {wire} v{preview.NextVersion} in place of {PromptArgs.Label(preview.InUseVersion)}.{WarningNote(lines)} Nothing was written; call save_prompt again with the same arguments and the `plan` value from the JSON below to save it.",
            Diffs(preview, result.Files));
    }

    private static void CheckTookIn(string? builtIn, string currentHash)
    {
        if (builtIn is not null)
        {
            PromptArgs.CurrentBuiltIn(builtIn, currentHash, "took_in_built_in");
        }
    }

    private static PromptWarningLine StaysFlagged(string update)
        => new(
            PromptArgs.Wire(PromptWarningKind.UpdateWaiting),
            $"{update} is waiting. It stays flagged after this save. To mark it taken in, merge it and pass took_in_built_in.",
            null, null, null, null);

    // The preview's warnings: the save's own and, when it does not say it took a waiting built-in update in, that the prompt stays flagged.
    private async Task<List<PromptWarningLine>> PreviewWarningsAsync(
        Guid projectId, PromptKey key, IReadOnlyList<PromptWarningDto> warnings, string? tookInBuiltIn, CancellationToken cancellationToken)
    {
        var lines = Lines(warnings);
        if (tookInBuiltIn is null)
        {
            var page = await reads.PageAsync(projectId, ProjectRole.Admin, cancellationToken);
            if (page.Stages.SelectMany(stage => stage.Prompts).Single(p => p.Key == key).Update is { } update)
            {
                lines.Add(StaysFlagged($"A ShipLean update from {update.ChangedLabel}"));
            }
        }

        return lines;
    }

    private static List<PromptFileLine> FileLines(IReadOnlyList<PromptFile> files)
        => [.. files.Select(file => new PromptFileLine(file.Name, Encoding.UTF8.GetByteCount(file.Text)))];

    // The text's diff, then one per changed file with its size.
    private static string Diffs(PromptSavePreviewDto preview, IReadOnlyList<PromptFileLine> files)
    {
        var blocks = new List<string>();
        if (preview.Patch.Length > 0)
        {
            blocks.Add(Fenced(preview.Patch));
        }

        foreach (var change in preview.FileChanges)
        {
            var size = files.FirstOrDefault(file => file.Name == change.Name) is { } line ? $", {line.Bytes} bytes" : string.Empty;
            blocks.Add($"`{change.Name}` ({PromptArgs.Wire(change.Change)}{size})\n\n{Fenced(change.Patch)}");
        }

        return string.Join("\n\n", blocks);
    }

    // A fence longer than any run of backticks inside, so a file's own fences don't end it.
    private static string Fenced(string patch)
    {
        var length = 3;
        while (patch.Contains(new string('`', length), StringComparison.Ordinal))
        {
            length++;
        }

        var fence = new string('`', length);
        return $"{fence}diff\n{patch.TrimEnd('\n')}\n{fence}";
    }

    private static List<PromptWarningLine> Lines(IReadOnlyList<PromptWarningDto> warnings)
        => [.. warnings.Select(w => new PromptWarningLine(PromptArgs.Wire(w.Kind), w.Message, w.Placeholder, w.Tag, w.Line, w.File))];

    private static string WarningNote(IReadOnlyList<PromptWarningLine> warnings)
        => warnings.Count == 0 ? string.Empty : $" Warnings ({warnings.Count}): {string.Join(" ", warnings.Select(w => w.Message))}";
}
