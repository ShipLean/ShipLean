using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.Mcp.Usage;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// Marks or unmarks files already on a Feature, without touching the files, so an agent can audit marks. It works with Design off, and with design review off (C8).
[McpServerToolType]
internal sealed class MarkAttachmentTool(ItemResolver items, IScreenMockupMarks marks, CaptureSupport support, ICurrentRequest request)
{
    private const string NotFound = "not_found";

    [McpServerTool(Name = "mark_attachment"), McpScope(McpScopes.Write)]
    [Description("Mark or unmark files on a Feature as screen mock-ups and as designs to review, by name, without changing the files. Pass screen_mockup, design or both. Only a picture or an HTML page on a Feature can be a screen mock-up and only an HTML page on a Feature can be a design; unmarking always works. Marked files show on the Feature and under Design › Mock-ups. Each name is done on its own and gets its own line in the result: marked, unmarked, or why it was refused. The call fails only when every name failed. It works whether or not the project has Design turned on.")]
    public async Task<CallToolResult> MarkAttachment(
        [Description("The Feature's key, such as SHIP-12.")] string item,
        [Description("The attachment file names, such as [\"dashboard.html\", \"dashboard-light.png\"].")] IReadOnlyList<string> names,
        [Description("True to mark the files as screen mock-ups, false to unmark them. Leave out to keep the screen mock-up mark.")] bool? screen_mockup = null,
        [Description("True to mark HTML pages as designs to review, false to unmark them. Leave out to keep the design mark.")] bool? design = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(item, ProjectRole.Member, field: "item", cancellationToken: cancellationToken);
        var wanted = (names ?? []).Select(name => name?.Trim() ?? string.Empty).Where(name => name.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (wanted.Count == 0)
        {
            throw ApiException.Validation("Pass at least one attachment name.", "names");
        }

        if (screen_mockup is null && design is null)
        {
            throw ApiException.Validation("Pass screen_mockup, design or both.", "screen_mockup");
        }

        if (design is not null && screen_mockup is null && request.Items is { } bag)
        {
            bag[ToolUsageFilter.EventItem] = UsageEventNames.AttachmentDesignMarked;
        }

        var results = await marks.SetAsync(resolved.Id, wanted, screen_mockup, design, cancellationToken);
        if (results.All(result => result.Error is not null))
        {
            throw results.All(result => result.Error == NotFound)
                ? ApiException.NotFound($"{resolved.Key} has no attachment named {string.Join(", ", results.Select(result => $"\"{result.Name}\""))}.")
                : ApiException.Validation(string.Join(" ", results.Select(result => $"{result.Name}: {(result.Error == NotFound ? "no such attachment." : result.Error)}")), "names");
        }

        var project = await support.ProjectOfAsync(resolved, cancellationToken);
        var lines = results.Select(Line).ToList();
        var result = new MarkAttachmentResult(project.Key, McpOpenUrls.WorkItem(await support.BaseUrlAsync(cancellationToken), project.Key, resolved.Key), resolved.Key, lines);
        var done = lines.Where(line => line.Error is null).ToList();
        // The word comes from the lines, so it never contradicts them: "marked" or "unmarked" when every done line says the same, else "updated".
        var word = done.Select(line => line.Status).Distinct().ToList() is [var only] ? only : "updated";
        return CaptureSupport.Reply(result, $"{done.Count} of {lines.Count} files {word} on {resolved.Key}{(done.Count < lines.Count ? "; the rest were refused, see results" : string.Empty)}.");
    }

    private static MarkAttachmentLine Line(ScreenMockupMarkResult result)
        => new(result.Name, result.Error ?? (result.ScreenMockup == true || result.Design == true ? "marked" : "unmarked"), result.ScreenMockup, result.Error, result.Design);
}
