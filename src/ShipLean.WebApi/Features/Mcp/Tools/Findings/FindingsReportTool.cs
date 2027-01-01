using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Findings.Report;
using ShipLean.Contracts.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Tools.Findings;

[McpServerToolType]
internal sealed class FindingsReportTool(ProjectResolver projects, IFindingsReport report, IAgentAddresses addresses)
{
    [McpServerTool(Name = "findings_report"), McpScope(McpScopes.Read)]
    [Description("What people and agents used in the project's app, from Findings: uses and people for each name over the last days, against the same length of time before. List names to add them up, counting each person once; list a web event and an MCP tool together when they are the same feature. With by_tag, the listed names are also split by that tag's value, which is how an A/B test is read.")]
    public async Task<CallToolResult> FindingsReport(
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("The length of each period in days, 1 to 180. 28 by default.")] int days = 28,
        [Description("1 to 20 event or tool names to report on and add up. Left out, the 50 most used.")] IReadOnlyList<string>? names = null,
        [Description("One installation, the host the app runs on, such as notes.example.com. Left out, all of them.")] string? installation = null,
        [Description("A tag's name, 1 to 40 characters, to split the listed names by. Needs names.")] string? by_tag = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        // TODO: the arguments go through unchecked; validation errors on days, names, installation and by_tag replace this.
        var read = await report.GetAsync(resolved.Id, new FindingsReportQuery(days, names, installation, by_tag), cancellationToken);
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;

        var result = read with { Project = resolved.Key, OpenUrl = McpOpenUrls.Findings(issuer, resolved.Key) };
        // TODO: a stand-in summary line; one that gives the listed names' uses, the period before and the people replaces it.
        return PlanningReply.Of(result, $"{resolved.Key} findings: {result.Names.Count} names over {result.Days} days.");
    }
}
