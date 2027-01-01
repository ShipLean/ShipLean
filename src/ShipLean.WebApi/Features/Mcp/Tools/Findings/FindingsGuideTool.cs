using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Findings.Names;
using ShipLean.Contracts.Mcp;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Tools.Findings;

[McpServerToolType]
internal sealed class FindingsGuideTool(ProjectResolver projects, IFindingsNames findingsNames, IAgentAddresses addresses)
{
    private const int MaxNames = 200;

    [McpServerTool(Name = "findings_guide"), McpScope(McpScopes.Read)]
    [Description("How to add Findings, which counts what people and agents use, to an app. Returns one part as Markdown (web, mcp or setup; without part, the list of parts) and the names already in use, so you can reuse one. Read it before you add tracking.")]
    public async Task<CallToolResult> FindingsGuide(
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("web, mcp or setup. Left out, the list of parts.")] string? part = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        var names = await findingsNames.ListAsync(resolved.Id, cancellationToken);
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;

        // TODO: every part answers the list of parts; the part's own Markdown, and a validation error on part for an unknown one, replace it.
        var result = new FindingsGuideResult(
            resolved.Key, McpOpenUrls.Findings(issuer, resolved.Key), string.IsNullOrWhiteSpace(part) ? null : part, Read("index.md"),
            [.. names.OrderByDescending(n => n.Source == "web").ThenBy(n => n.Name, StringComparer.Ordinal).Take(MaxNames)]);
        return PlanningReply.Of(result, $"The Findings guide for {resolved.Key}; the Markdown follows.", result.Markdown);
    }

    private static string Read(string file)
    {
        var name = $"findings-guide/{file}";
        using var stream = typeof(FindingsGuideTool).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The embedded guide file {name} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
