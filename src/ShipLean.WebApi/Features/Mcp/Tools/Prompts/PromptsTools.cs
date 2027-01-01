using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Prompts;
using System.Text;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// Lists a project's prompts, or reads one: its facts, the text of a version and its versions (Ways of working). Member.
[McpServerToolType]
internal sealed class PromptsTools(ProjectResolver projects, IProjectAccess access, CaptureSupport support, IPromptReads reads)
{
    [McpServerTool(Name = "prompts"), McpScope(McpScopes.Read)]
    [Description("Read the project's prompts: the instructions ShipLean gives agents at each stage (Ways of working). Without `prompt` it lists every prompt with its status, the version in use and how many versions it has. With `prompt` it returns that prompt's details, its versions (newest first, with who saved each and why), the full text of the version in use, or of `version` when given, and the names and sizes of that version's files. A prompt can have files next to its text, which the text tells an agent to open: pass `file` to read one. Read a prompt this way, and each file you want to change, before you change it with save_prompt. When a newer ShipLean built-in is waiting (status builtInUpdated), `update` has the built-in's change and the version in use with that change merged in (conflict markers where both changed the same lines). A project admin can take it in with save_prompt, or turn it down with keep_prompt; do either only when the person you work for asks. " + PromptArgs.HowToTakeIn)]
    public async Task<CallToolResult> Prompts(
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("A prompt's key, such as guide or work. Leave it out to list every prompt.")] string? prompt = null,
        [Description("The version whose text to return. A version number such as 3, or \"built-in\". Defaults to the version in use.")] JsonElement? version = null,
        [Description("The name of one of that version's files. `text` is then that file's raw text instead of the prompt's.")] string? file = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        var role = await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);
        var baseUrl = await support.BaseUrlAsync(cancellationToken);
        var page = await reads.PageAsync(resolved.Id, role, cancellationToken);
        if (prompt is null)
        {
            if (file is not null)
            {
                throw ApiException.Validation("Name the `prompt` whose file you want.", "prompt");
            }

            return await ListAsync(resolved, baseUrl, page, cancellationToken);
        }

        var key = PromptArgs.Key(prompt);
        if (version is { ValueKind: JsonValueKind.String } named && named.GetString()!.Trim().StartsWith($"{PromptArgs.BuiltIn}@", StringComparison.OrdinalIgnoreCase))
        {
            throw ApiException.Validation(
                $"Here `{PromptArgs.BuiltIn}` is the current built-in. To open a file of the version you were given, use the prompt_file tool.", "version");
        }

        var wanted = version is null ? (int?)null : PromptArgs.Version(version, "version");
        var asked = version is not null;
        var dto = page.Stages.SelectMany(stage => stage.Prompts).Single(p => p.Key == key);
        var history = await reads.HistoryAsync(resolved.Id, key, cancellationToken);
        var inUse = history.Versions.FirstOrDefault(v => v.InUse);
        var (textOf, text, files) = TextFor(dto, history, inUse, asked, wanted);
        var wire = PromptKeys.ToWire(key);
        PromptFileDto? opened = null;
        if (file is not null)
        {
            opened = files.FirstOrDefault(f => string.Equals(f.Name, file.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw ApiException.NotFound(
                    $"{wire} {textOf} has no file called {file}. {(files.Count == 0 ? "It has no files." : $"Its files: {string.Join(", ", files.Select(f => f.Name))}.")}", "file");
            text = opened.Text;
        }

        // An agent that reads only the JSON must not take a file's text for the prompt's.
        var shown = opened is null ? textOf : $"{opened.Name} of {textOf}";
        var detail = new PromptDetailResult(
            resolved.Key, McpOpenUrls.Prompts(baseUrl, resolved.Key, wire), wire, dto.Name, dto.File, dto.WhenRuns, dto.ServedBy, dto.ReadBy,
            PromptArgs.Wire(dto.Status), inUse?.Number, dto.Placeholders, dto.InsertedParts, shown, text,
            history.Versions.Select(v => new PromptVersionLine(v.Number, v.Note, v.By, v.Agent, v.AtLabel, PromptKeys.ToWire(v.Source), v.InUse)).ToList(),
            role >= ProjectRole.Admin, [.. files.Select(f => new PromptFileLine(f.Name, f.Bytes))], opened?.Name,
            dto.Update is { } update ? PromptUpdateLine.From(dto.BuiltInRef, update) : null);
        var what = opened is null ? $"the text of {textOf}" : shown;
        var listed = opened is null && files.Count > 0 ? $" Its files, to read with `file`: {string.Join(", ", files.Select(f => f.Name))}." : string.Empty;
        var waiting = detail.Update is null ? string.Empty : " A ShipLean update is waiting: see `update`.";
        return PlanningReply.Of(detail, $"{wire}: {what} is in the Markdown below.{listed}{waiting}", text);
    }

    private async Task<CallToolResult> ListAsync(ResolvedProject resolved, string baseUrl, PromptsPageDto page, CancellationToken cancellationToken)
    {
        var lines = new List<PromptLine>();
        foreach (var stage in page.Stages)
        {
            foreach (var dto in stage.Prompts)
            {
                var count = dto.Custom is null ? 0 : (await reads.HistoryAsync(resolved.Id, dto.Key, cancellationToken)).Versions.Count;
                var inUse = dto.Custom is { InUse: true } custom ? custom.Number : (int?)null;
                lines.Add(new PromptLine(PromptKeys.ToWire(dto.Key), dto.Name, PromptArgs.Wire(stage.Id), PromptArgs.Wire(dto.Status), inUse, count, dto.Placeholders));
            }
        }

        var list = new PromptsListResult(resolved.Key, McpOpenUrls.Prompts(baseUrl, resolved.Key), lines, page.CanEdit, page.CustomCount);
        var table = new StringBuilder("| Prompt | Stage | Status | In use | Versions |\n|---|---|---|---|---|\n");
        foreach (var line in lines)
        {
            table.Append($"| {line.Key} | {line.Stage} | {line.Status} | {(line.InUseVersion is { } n ? $"v{n}" : "built-in")} | {line.Versions} |\n");
        }

        return PlanningReply.Of(list, $"{lines.Count} prompts in {resolved.Key}: {page.CustomCount} custom.", table.ToString());
    }

    private static (string TextOf, string Text, IReadOnlyList<PromptFileDto> Files) TextFor(
        PromptDto dto, PromptHistoryDto history, PromptVersionDto? inUse, bool asked, int? wanted)
    {
        if (!asked)
        {
            return inUse is null ? (PromptArgs.BuiltIn, dto.BuiltInText, dto.BuiltInFiles) : (PromptArgs.Label(inUse.Number), inUse.Text, inUse.Files);
        }

        if (wanted is not { } number)
        {
            return (PromptArgs.BuiltIn, dto.BuiltInText, dto.BuiltInFiles);
        }

        var found = history.Versions.FirstOrDefault(v => v.Number == number)
            ?? throw ApiException.NotFound($"There is no version {number} of {PromptKeys.ToWire(dto.Key)}.", "version");
        return (PromptArgs.Label(number), found.Text, found.Files);
    }
}
