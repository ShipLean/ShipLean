using System.ComponentModel;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.DesignReview;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.DesignReview;

// An agent working a design over MCP, with no relay, answers its comments in the shape of the shiplean-design-reply block (C5). The tool stays listed when design review is off
// and refuses with design_review_disabled (a tool list has no project).
[McpServerToolType]
internal sealed class ReplyToDesignTool(ProjectResolver projects, DesignReplyCommands commands, CaptureSupport support)
{
    [McpServerTool(Name = "reply_to_design"), McpScope(McpScopes.Write)]
    [Description("Answer the comments on a design under review: one reply per comment, posted as the design agent. changed true means you made the change, so the comment is resolved in the design's current version; changed false posts the reply and leaves the comment open (you did not make the change, or you ask a question back). Read the comments with design_review first and upload the new version with the design's upload link if you changed the page. Every comment id must be a comment on this design; nothing is stored if one is not. It fails with design_review_disabled when the project has design review off.")]
    public async Task<CallToolResult> ReplyToDesign(
        [Description("The Feature's key, such as SHIP-104.")] string feature,
        [Description("The design's file name, such as review.html.")] string name,
        [Description("One entry per comment answered: { comment: the comment's id, changed: true or false, reply: your answer in plain text }.")] IReadOnlyList<DesignReplyEntry> replies,
        [Description("An optional one-line summary of what changed. It is not stored.")] string? summary = null,
        CancellationToken cancellationToken = default)
    {
        var key = feature?.Trim().ToUpperInvariant() ?? string.Empty;
        var dash = key.LastIndexOf('-');
        if (dash <= 0)
        {
            throw ApiException.Validation("Give the Feature's key, such as SHIP-104.", "feature");
        }

        var items = (replies ?? []).Select(r => new DesignAgentReplyItem(r.Comment, r.Changed, r.Reply?.Trim() ?? string.Empty)).ToList();
        if (items.Any(i => i.Comment == Guid.Empty || i.Reply.Length == 0 || i.Reply.Length > DesignReviewLimits.CommentBody)
            || items.Select(i => i.Comment).Distinct().Count() != items.Count || items.Count > DesignReviewLimits.BatchItems)
        {
            throw ApiException.Validation($"Each reply needs a comment id (once each) and a reply of 1 to {DesignReviewLimits.CommentBody} characters; send at most {DesignReviewLimits.BatchItems}.", "replies");
        }

        var resolved = await projects.ResolveAsync(key[..dash], forWrite: true, cancellationToken);
        var outcome = await commands.ReplyAsync(resolved.Id, key, name, new DesignAgentReply(items, summary), cancellationToken);
        var baseUrl = (await support.BaseUrlAsync(cancellationToken)).TrimEnd('/');
        var openUrl = $"{baseUrl}/p/{Uri.EscapeDataString(resolved.Key)}/design/mockups/{Uri.EscapeDataString(key)}?file={Uri.EscapeDataString(name)}";
        return CaptureSupport.Reply(new ReplyToDesignResult(resolved.Key, openUrl, outcome.Replied, outcome.Resolved), $"{key} {name}: {outcome.Replied} replies posted, {outcome.Resolved} comments resolved.");
    }

    public sealed record DesignReplyEntry(
        [property: JsonPropertyName("comment")] Guid Comment,
        [property: JsonPropertyName("changed")] bool Changed,
        [property: JsonPropertyName("reply")] string? Reply);
}
