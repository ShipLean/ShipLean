using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// Design › Mock-ups for agents: the Features with marked files, one Feature's files with download links, or the files still to mark.
[McpServerToolType]
internal sealed class DesignMockupsTool(
    ProjectResolver projects, IProjectAccess access, IDesignMockupReads reads, IAttachmentStore attachments, IAgentAddresses addresses,
    ITransferTokens transfers, IDesignReviewGate reviewGate, ICurrentUser currentUser, ICurrentAgent agent, CaptureSupport support)
{
    [McpServerTool(Name = "design_mockups"), McpScope(McpScopes.Read)]
    [Description("See a project's screen mock-ups (Design › Mock-ups). With no item: one line per Feature that has marked files (key, state, label Proposed, In progress, Shipped or Dropped, screens, pages, designs, last added). With item: that Feature's marked HTML pages, including designs to review, and pictures (light and dark pictures paired), each page with design (true for a design to review) and open_comments, each with a short-lived download_url (10 minutes, reusable: curl -o <file> '<url>'). With unmarked true: the pictures and HTML pages on Features that are not marked yet, grouped by Feature, to audit and then mark with mark_attachment. It fails with design_disabled when the project has Design off.")]
    public async Task<CallToolResult> DesignMockups(
        [Description("The project key, such as SHIP. Needed when the user is in more than one project; read from item when that is given.")] string? project = null,
        [Description("A Feature's key, such as SHIP-104: give its files, with download links.")] string? item = null,
        [Description("True to list the files that could be marked as screen mock-ups but are not (a page that is a design to review is left out while design review is on).")] bool? unmarked = null,
        CancellationToken cancellationToken = default)
    {
        var itemKey = string.IsNullOrWhiteSpace(item) ? null : item.Trim();
        var projectKey = string.IsNullOrWhiteSpace(project) && itemKey is not null && itemKey.LastIndexOf('-') > 0 ? itemKey[..itemKey.LastIndexOf('-')] : project;
        var resolved = await projects.ResolveAsync(projectKey, forWrite: false, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);
        var baseUrl = (await support.BaseUrlAsync(cancellationToken)).TrimEnd('/');
        var openUrl = $"{baseUrl}/p/{Uri.EscapeDataString(resolved.Key)}/design/mockups" + (itemKey is null ? string.Empty : $"/{Uri.EscapeDataString(itemKey)}");

        if (unmarked == true)
        {
            var groups = await reads.UnmarkedAsync(resolved.Id, itemKey, cancellationToken);
            var lines = groups.Select(group => new DesignUnmarkedLine(group.Key, group.Title, group.Names)).ToList();
            return CaptureSupport.Reply(new DesignMockupsResult(resolved.Key, openUrl, Unmarked: lines),
                $"{lines.Sum(line => line.Names.Count)} unmarked pictures and pages on {lines.Count} Features.");
        }

        if (itemKey is null)
        {
            var list = await reads.ListAsync(resolved.Id, cancellationToken);
            var reviewOn = await reviewGate.IsEnabledAsync(resolved.Id, cancellationToken);
            var lines = list.Features.Select(f => new DesignMockupsFeatureLine(f.Key, f.Title, f.State.Name, LabelText(f.Label), f.ScreenCount, f.PageCount, f.LastAddedLabel, reviewOn ? f.DesignCount : null)).ToList();
            return CaptureSupport.Reply(new DesignMockupsResult(resolved.Key, openUrl, Features: lines), $"{lines.Count} Features with screen mock-ups.");
        }

        var feature = await reads.FeatureAsync(resolved.Id, itemKey, cancellationToken);
        var files = await FilesAsync(feature, await reviewGate.IsEnabledAsync(resolved.Id, cancellationToken), cancellationToken);
        var result = new DesignMockupsResult(resolved.Key, openUrl, Feature: files);
        return CaptureSupport.Reply(result, $"{feature.Key} ({LabelText(feature.Label)}): {files.Pages.Count} pages and {files.Screens.Count} screens. Download links last 10 minutes.");
    }

    private async Task<DesignMockupsFeatureFiles> FilesAsync(FeatureMockupsDto feature, bool review, CancellationToken cancellationToken)
    {
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;
        if ((feature.Pages.Count > 0 || feature.Screens.Count > 0) && RequestOrigin.HostIsClusterService(issuer))
        {
            throw ApiException.Validation("There is no download URL: the only host available is a cluster service name, which a laptop cannot open. Ask an admin to set base_url to the public origin.");
        }

        var types = (await attachments.ListAsync(feature.Id, cancellationToken)).ToDictionary(a => a.Id, a => a.ContentType);
        async Task<DesignMockupsFile> LinkAsync(Guid id, string name, bool? design = null, int? openComments = null)
        {
            var issued = await transfers.IssueAsync(
                new NewTransfer(TransferKind.Download, feature.Id, id, name, types.GetValueOrDefault(id, "application/octet-stream"), currentUser.Id,
                    support.AgentAuthorizationId(), AgentStamp.Of(agent) ?? "Agent"),
                cancellationToken);
            return new DesignMockupsFile(name, $"{issuer.TrimEnd('/')}/api/downloads/{issued.Token}", issued.ExpiresAt, design, openComments);
        }

        var pages = new List<DesignMockupsFile>();
        foreach (var page in feature.Pages)
        {
            pages.Add(await LinkAsync(page.Id, page.Name, review ? page.Design : null, review ? page.OpenComments : null));
        }

        var screens = new List<DesignMockupsScreen>();
        foreach (var screen in feature.Screens)
        {
            var light = await LinkAsync(screen.Light.Id, screen.Light.Name);
            var dark = screen.Dark is null ? null : await LinkAsync(screen.Dark.Id, screen.Dark.Name);
            screens.Add(new DesignMockupsScreen(screen.Name, light, dark));
        }

        return new DesignMockupsFeatureFiles(feature.Key, feature.Title, feature.State.Name, LabelText(feature.Label), feature.LastAddedLabel, pages, screens);
    }

    private static string LabelText(MockupLabel label) => label switch
    {
        MockupLabel.Proposed => "Proposed",
        MockupLabel.InProgress => "In progress",
        MockupLabel.Shipped => "Shipped",
        _ => "Dropped",
    };
}
