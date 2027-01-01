using System.Text;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Prompts.Files;
using ShipLean.Application.Features.Prompts.Sections;
using ShipLean.Application.Features.Prompts.Updates;
using ShipLean.Application.Features.Prompts.Writes;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.Core;

namespace ShipLean.Application.Features.Prompts.Reads;

public sealed class DbPromptReads(NpgsqlDataSource dataSource, IBuiltInPrompts builtIns, IViewerZone viewerZone, TimeProvider clock) : IPromptReads
{
    private const string VersionColumns =
        """
        v.prompt, v.id, v.number, v.text, v.base_hash AS BaseHash, b.text AS BaseText, b.first_seen_at AS BaseFirstSeen, v.note, v.source,
        COALESCE(u.name, 'ShipLean') AS "By", v.created_at AS CreatedAt, v.agent_name AS AgentName,
        v.files::text AS Files, b.files::text AS BaseFiles
        """;

    private const string VersionJoins =
        """
        FROM prompt_version v
        JOIN prompt_built_in b ON b.prompt = v.prompt AND b.hash = v.base_hash
        LEFT JOIN app_user u ON u.id = v.created_by
        """;

    public async Task<PromptsPageDto> PageAsync(Guid projectId, ProjectRole role, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var admins = (await connection.QueryAsync<string>(new CommandDefinition(
            """
            SELECT u.name
            FROM project_member m
            JOIN app_user u ON u.id = m.user_id
            WHERE m.project_id = @projectId AND m.role = 'admin' AND m.archived_at IS NULL
            ORDER BY u.name
            """,
            new { projectId }, cancellationToken: cancellationToken))).ToList();
        var versions = (await connection.QueryAsync<PromptVersionRow>(new CommandDefinition(
            $"SELECT {VersionColumns} {VersionJoins} WHERE v.project_id = @projectId ORDER BY v.prompt, v.number DESC",
            new { projectId }, cancellationToken: cancellationToken))).ToLookup(row => row.Prompt);
        var pointers = (await connection.QueryAsync<PromptPointerRow>(new CommandDefinition(
            "SELECT prompt, in_use_version_id AS InUseVersionId, kept_built_in_hash AS KeptBuiltInHash FROM project_prompt WHERE project_id = @projectId",
            new { projectId }, cancellationToken: cancellationToken))).ToDictionary(row => row.Prompt);
        var current = (await connection.QueryAsync<PromptBuiltInRow>(new CommandDefinition(
            "SELECT prompt, hash, text, first_seen_at AS FirstSeenAt FROM prompt_built_in",
            cancellationToken: cancellationToken))).ToDictionary(row => (row.Prompt, row.Hash));

        var prompts = builtIns.All.ToDictionary(facts => facts.Key, facts =>
        {
            var wire = PromptKeys.ToWire(facts.Key);
            return Prompt(facts, versions[wire].ToList(), pointers.GetValueOrDefault(wire), current);
        });
        var stages = builtIns.Stages
            .Select(stage => new PromptStageDto(stage.Id, stage.Name, stage.When,
                [.. builtIns.All.Where(f => f.Stage == stage.Id).Select(f => prompts[f.Key])]))
            .ToList();
        var customCount = prompts.Values.Count(p => p.Status is PromptStatus.Custom or PromptStatus.BuiltInUpdated);
        return new PromptsPageDto(
            stages, customCount, role == ProjectRole.Admin, admins, [.. PromptAgents.All.Select(id => new PromptAgentDto(id, PromptAgents.Label(id)))], builtIns.BuiltInOnly, PromptTextRules.Rules);
    }

    public async Task<PromptMarkDto> MarkAsync(Guid projectId, ProjectRole role, CancellationToken cancellationToken = default)
    {
        if (role != ProjectRole.Admin)
        {
            return new PromptMarkDto(0);
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var inUse = (await connection.QueryAsync<PromptMarkRow>(new CommandDefinition(
            """
            SELECT p.prompt, v.base_hash AS BaseHash, p.kept_built_in_hash AS KeptBuiltInHash
            FROM project_prompt p
            JOIN prompt_version v ON v.id = p.in_use_version_id
            WHERE p.project_id = @projectId
            """,
            new { projectId }, cancellationToken: cancellationToken))).ToDictionary(row => row.Prompt);
        return new PromptMarkDto(builtIns.All.Count(facts => inUse.TryGetValue(PromptKeys.ToWire(facts.Key), out var row)
            && PromptWaitingRule.IsBehind(row.BaseHash, row.KeptBuiltInHash, builtIns.Hash(facts.Key))));
    }

    public async Task<PromptHistoryDto> HistoryAsync(Guid projectId, PromptKey key, CancellationToken cancellationToken = default)
    {
        var rows = await ProjectVersionsAsync(projectId, key, cancellationToken);
        var inUse = rows.InUseId;
        var zone = viewerZone.Zone;
        var versions = rows.Versions
            .Select((v, index) =>
            {
                var files = PromptFileRules.FromJson(v.Files);
                // Newest first, so the next row is the version numbered one lower; the oldest is compared with the built-in it started from.
                var before = PromptFileRules.FromJson(index + 1 < rows.Versions.Count ? rows.Versions[index + 1].Files : v.BaseFiles);
                return new PromptVersionDto(v.Number, v.Note, v.By ?? "ShipLean", Label(v.CreatedAt, zone), v.Id == inUse,
                    Enum.GetValues<PromptVersionSource>().First(s => PromptKeys.ToWire(s) == v.Source), v.Text, v.AgentName, FileDtos(files),
                    PromptFileDiff.Label(before, files));
            })
            .ToList();
        var oldest = rows.Versions.LastOrDefault();
        return new PromptHistoryDto(key, versions, oldest is null ? null : BaseLabel(oldest.BaseFirstSeen, zone));
    }

    public async Task<PromptAssembledDto> AssembledAsync(Guid projectId, PromptKey key, string agent, CancellationToken cancellationToken = default)
    {
        var rows = await ProjectVersionsAsync(projectId, key, cancellationToken);
        var facts = builtIns.Facts(key);
        var inUse = rows.Versions.FirstOrDefault(v => v.Id == rows.InUseId);
        var text = inUse?.Text ?? builtIns.Text(key);
        var label = PromptAgents.Label(agent);
        var untagged = AgentSections.Filter(text, PromptAgents.Other);
        var forAgent = AgentSections.Filter(text, agent);
        var layers = new List<PromptLayerDto>
        {
            new(PromptLayerKind.ServerInstructions, "Server instructions", builtIns.ServerInstructions, false, "Sent when the agent connects. Same for every project."),
            new(PromptLayerKind.Prompt, inUse is null ? $"{facts.Name} \u2014 built-in" : $"{facts.Name} \u2014 custom v{inUse.Number}", untagged, false, PromptNote(facts)),
        };
        if (agent != PromptAgents.Other)
        {
            var own = SectionLines(untagged, forAgent);
            layers.Add(new PromptLayerDto(PromptLayerKind.AgentSections, "Agent-specific sections", own, false, SectionNote(text, agent, label)));
        }
        var files = inUse is null ? PromptFileRules.Normalised(builtIns.Files(key)) : PromptFileRules.FromJson(inUse.Files);
        var filesBlock = string.Empty;
        if (files.Count > 0)
        {
            var version = inUse is null ? PromptVersionRef.OfBuiltIn(builtIns.Hash(key)) : PromptVersionRef.OfVersion(inUse.Number);
            (filesBlock, var note) = key switch
            {
                // Their agents have no tools, so they always get the text itself.
                PromptKey.IssueProposal or PromptKey.Design => (PromptFilesBlock.Inline(files, agent), "The files\u2019 text goes with the prompt."),
                PromptKey.SprintDemo or PromptKey.FeatureDemo => (await FileListAsync(projectId, key, version, files, cancellationToken),
                    "Your own agent gets this list. A demo ShipLean starts gets the files\u2019 text until its relay can open them."),
                _ => (await FileListAsync(projectId, key, version, files, cancellationToken),
                    "Only this list goes with the prompt. The agent opens each file by its name."),
            };
            layers.Add(new PromptLayerDto(PromptLayerKind.Files, $"Files, {files.Count}", filesBlock, false, note));
        }
        if (key is PromptKey.Work or PromptKey.Guide or PromptKey.Brief or PromptKey.Lead)
        {
            layers.Add(new PromptLayerDto(PromptLayerKind.WaysOfWorking, "Ways of working", null, true, "Added after the prompt once the project has them."));
        }
        layers.Add(new PromptLayerDto(PromptLayerKind.ClientNotes, "Notes for the connecting agent", null, true, "Per-client notes, added last."));
        var received = new ResolvedPrompt(key, forAgent, inUse?.Number, agent, builtIns.Hash(key), filesBlock).WithFiles(forAgent);
        return new PromptAssembledDto(key, agent, layers, received);
    }

    // The list an agent with the prompt_file tool gets, as the page shows it: no item, and no agent in it.
    private async Task<string> FileListAsync(
        Guid projectId, PromptKey key, PromptVersionRef version, IReadOnlyList<PromptFile> files, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var projectKey = await connection.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT key FROM project WHERE id = @projectId", new { projectId }, cancellationToken: cancellationToken));
        return PromptFilesBlock.List(projectKey, key, version, null, null, files);
    }

    // "`get_brief` on a task. ShipLean fills in 3 placeholders." The layer note is plain text, so the facts' backticks go.
    private static string PromptNote(PromptFacts facts)
    {
        var count = facts.Placeholders.Count;
        var fills = count switch
        {
            0 => "no placeholders",
            1 => "1 placeholder",
            _ => $"{count} placeholders",
        };
        return $"{facts.ServedBy.Replace("`", "", StringComparison.Ordinal)}. ShipLean fills in {fills}.";
    }

    private static string SectionNote(string text, string agent, string label)
    {
        var count = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Count(line => line.Trim() == $"<{agent}>");
        if (count == 0 || AgentSections.Check(text).Count > 0)
        {
            return $"No sections for {label}";
        }
        var noun = count == 1 ? "section" : "sections";
        return $"{count} {noun} for {label}; the rest are dropped.";
    }

    // The lines the agent gets beyond the untagged text: filtering keeps the untagged lines in order, so what is left over is the agent's sections.
    private static string? SectionLines(string untagged, string forAgent)
    {
        var rest = new List<string>();
        var remaining = untagged.Split('\n').ToList();
        foreach (var line in forAgent.Split('\n'))
        {
            var at = remaining.IndexOf(line);
            if (at == 0)
            {
                remaining.RemoveAt(0);
            }
            else
            {
                rest.Add(line);
            }
        }
        return rest.Count == 0 ? null : string.Join('\n', rest);
    }

    private PromptDto Prompt(PromptFacts facts, List<PromptVersionRow> versions, PromptPointerRow? pointer, Dictionary<(string, string), PromptBuiltInRow> builtInRows)
    {
        var zone = viewerZone.Zone;
        var currentText = builtIns.Text(facts.Key);
        var currentHash = builtIns.Hash(facts.Key);
        var inUse = pointer?.InUseVersionId is { } id ? versions.FirstOrDefault(v => v.Id == id) : null;
        var shown = inUse ?? versions.FirstOrDefault();
        var builtInRef = PromptVersionRef.OfBuiltIn(currentHash).ToString();
        var inUseRef = inUse is null ? builtInRef : PromptVersionRef.OfVersion(inUse.Number).ToString();
        var currentFiles = PromptFileRules.Normalised(builtIns.Files(facts.Key));
        IReadOnlyList<PromptFileChangeDto> yourFileChanges = [];
        // The parts every return shares.
        PromptDto Build(PromptStatus status, PromptCustomDto? custom, string? patch, PromptUpdateDto? update, int errors)
            => new(facts.Key, facts.File, facts.Name, facts.WhenRuns, facts.ServedBy, facts.ReadBy, facts.Note, facts.Placeholders, facts.InsertedParts,
                status, currentText, currentHash, custom, patch, update, errors, FileDtos(currentFiles), yourFileChanges, inUseRef, builtInRef);
        if (shown is null)
        {
            return Build(PromptStatus.BuiltIn, null, null, null, 0);
        }
        var files = PromptFileRules.FromJson(shown.Files);
        var baseFiles = PromptFileRules.FromJson(shown.BaseFiles);
        yourFileChanges = PromptFileDiff.Changes(baseFiles, files);
        PromptWaitingDto? waiting = null;
        if (PromptWaitingRule.IsBehind(shown.BaseHash, pointer?.KeptBuiltInHash, currentHash))
        {
            var changedAt = builtInRows[(PromptKeys.ToWire(facts.Key), currentHash)].FirstSeenAt;
            waiting = new PromptWaitingDto(Day(changedAt, zone), PromptDiff.Patch(shown.BaseText, currentText), PromptFileDiff.Changes(baseFiles, currentFiles));
        }
        var custom = new PromptCustomDto(shown.Number, shown.Text, inUse is not null, shown.By ?? "ShipLean", Label(shown.CreatedAt, zone), shown.Note,
            BaseLabel(shown.BaseFirstSeen, zone), shown.BaseText,
            FileDtos(files), FileDtos(baseFiles), waiting);
        var patch = PromptDiff.Patch(shown.BaseText, shown.Text);
        var errors = AgentSections.Check(shown.Text).Count
            + files.Where(file => file.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase)).Sum(file => AgentSections.Check(file.Text).Count);
        if (inUse is null)
        {
            return Build(PromptStatus.UsingBuiltIn, custom, patch, null, errors);
        }
        // In use, so it is the shown version.
        if (waiting is null)
        {
            return Build(PromptStatus.Custom, custom, patch, null, errors);
        }
        var merge = PromptMerge.Merge(inUse.BaseText, inUse.Text, currentText);
        // In use, so the shown version's files are the ones to merge.
        var fileMerge = PromptFileMerge.Merge(baseFiles, files, currentFiles);
        // A clean text merge can still be refused by the save. A conflicted one is the person's to edit.
        var problem = (merge.Clean ? TextProblem(merge.Text) : null) ?? fileMerge.Problem;
        var update = new PromptUpdateDto(waiting.ChangedLabel, BaseLabel(inUse.BaseFirstSeen, zone),
            waiting.Patch, merge.Clean && fileMerge.Clean && problem is null, merge.Text,
            fileMerge.FileChanges, FileDtos(fileMerge.Files), merge.Clean, problem);
        return Build(PromptStatus.BuiltInUpdated, custom, patch, update, errors);
    }

    // Why a save would refuse this text, or null.
    private static string? TextProblem(string text)
    {
        try
        {
            PromptTextRules.Text(text);
            return null;
        }
        catch (ApiException refused)
        {
            return refused.Message;
        }
    }

    private static IReadOnlyList<PromptFileDto> FileDtos(IReadOnlyList<PromptFile> files)
        => [.. files.Select(file =>
        {
            var bytes = Encoding.UTF8.GetByteCount(file.Text);
            return new PromptFileDto(file.Name, file.Text, bytes, PromptFileSize.Label(bytes));
        })];

    private async Task<(List<PromptVersionRow> Versions, Guid? InUseId)> ProjectVersionsAsync(Guid projectId, PromptKey key, CancellationToken cancellationToken)
    {
        var wire = PromptKeys.ToWire(key);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var versions = (await connection.QueryAsync<PromptVersionRow>(new CommandDefinition(
            $"SELECT {VersionColumns} {VersionJoins} WHERE v.project_id = @projectId AND v.prompt = @wire ORDER BY v.number DESC",
            new { projectId, wire }, cancellationToken: cancellationToken))).ToList();
        var inUse = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT in_use_version_id FROM project_prompt WHERE project_id = @projectId AND prompt = @wire",
            new { projectId, wire }, cancellationToken: cancellationToken));
        return (versions, inUse);
    }

    private string Label(DateTime utc, TimeZoneInfo zone) => Day(utc, zone);

    private string Day(DateTime utc, TimeZoneInfo zone) => DisplayDate.ShortDay(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), clock.GetUtcNow(), zone);

    private string BaseLabel(DateTime firstSeen, TimeZoneInfo zone) => Day(firstSeen, zone);
}
