using System.ComponentModel;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Prompts;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// Opens one file of a prompt by its name (C8). Member; without a project only a built-in's file, for anyone signed in.
[McpServerToolType]
internal sealed class PromptFileTools(
    ProjectResolver projects,
    IProjectAccess access,
    CaptureSupport support,
    IPromptFileReads files,
    IPromptFileText fileText,
    IPromptServingLog servingLog,
    IConnectedAgent connectedAgent,
    ICurrentUser currentUser,
    TimeProvider time)
{
    [McpServerTool(Name = "prompt_file"), McpScope(McpScopes.Read)]
    [Description("Open one file of a ShipLean prompt. Use it when a prompt you were given lists files and you have reached the step that names one. Pass the project, prompt, version, item, agent and file name as the prompt's \"## Files\" list gives them. Returns the file's text.")]
    public async Task<CallToolResult> PromptFile(
        [Description("The prompt's key, such as sprintDemo.")] string prompt,
        [Description("The file's name, such as stage.py.")] string name,
        [Description("The version the list gives, such as v4 or built-in@1a2b3c4d.")] JsonElement version,
        [Description("The project key the list gives, such as SHIP. Needed with a version number.")] string? project = null,
        [Description("The work item you are doing, such as SHIP-12, when the list gives one.")] string? item = null,
        [Description("The agent the text is filtered for, when the list gives one. Defaults to you.")] string? agent = null,
        CancellationToken cancellationToken = default)
    {
        // Access comes before anything else is looked at. No project is never filled in with the caller's latest one.
        var resolved = string.IsNullOrWhiteSpace(project) ? null : await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        if (resolved is not null)
        {
            await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);
        }

        var key = PromptArgs.Key(prompt);
        var versionRef = Version(version);
        if (versionRef.Version is not null && resolved is null)
        {
            throw ApiException.Validation("A version number needs its project. Pass project, as the prompt's list of files gives it.", "project");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw ApiException.Validation("name must be a file's name, such as stage.py.", "name");
        }

        var named = Agent(agent);
        var connected = named is null ? connectedAgent.Current : null;
        var readAs = named ?? connected!.Id;
        var (file, builtInHash) = await files.OpenAsync(resolved?.Id, key, versionRef, name.Trim(), cancellationToken);
        if (resolved is not null)
        {
            // An item that can't be a key is left out, like one that doesn't exist: recording it must not stop the read.
            var itemKey = ItemResolver.IsKey(item) ? item : null;
            var source = connected is null ? null : PromptArgs.Wire(connected.Source);
            await servingLog.RecordAsync(
                new PromptServing(
                    resolved.Id, key, versionRef.Version, builtInHash, readAs, connected?.Raw, source, itemKey, currentUser.Id, time.GetUtcNow(), file.Name),
                cancellationToken);
        }

        var wire = PromptKeys.ToWire(key);
        var baseUrl = await support.BaseUrlAsync(cancellationToken);
        var openUrl = resolved is null ? baseUrl : McpOpenUrls.Prompts(baseUrl, resolved.Key, wire);
        var text = fileText.For(file, readAs);
        var result = new PromptFileResult(resolved?.Key, openUrl, wire, file.Name, versionRef.ToString(), Encoding.UTF8.GetByteCount(file.Text), text);
        return PlanningReply.Of(result, $"{file.Name} of {wire} {versionRef} is in the Markdown below.", text);
    }

    // "v4", "4" or "built-in@1a2b3c4d". A bare built-in is refused: it could be another one than the agent was given.
    private static PromptVersionRef Version(JsonElement value)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : value.GetRawText();
        return PromptVersionRef.TryParse(text, out var reference) && (reference.Version is not null || reference.BuiltIn is not null)
            ? reference
            : throw ApiException.Validation("version must be the one the prompt's list of files gives, such as v4 or built-in@1a2b3c4d.", "version");
    }

    private static string? Agent(string? agent)
    {
        var wanted = agent?.Trim();
        if (string.IsNullOrEmpty(wanted))
        {
            return null;
        }

        return PromptAgents.All.Contains(wanted)
            ? wanted
            : throw ApiException.Validation($"There is no agent \"{agent}\". Use one of: {string.Join(", ", PromptAgents.All)}.", "agent");
    }
}
