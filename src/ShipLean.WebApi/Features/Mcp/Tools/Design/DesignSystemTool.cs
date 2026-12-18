using System.ComponentModel;
using System.Text;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.TaskChanges;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// Design › Overview and Tokens for agents. It uses only the Design contracts, never the feature's own types.
[McpServerToolType]
internal sealed class DesignSystemTool(ProjectResolver projects, IProjectAccess access, IDesignSystemReads reads, IRepoAddresses addresses, CaptureSupport support)
{
    private const int ReadmeLimitBytes = 8 * 1024;

    [McpServerTool(Name = "design_system"), McpScope(McpScopes.Read)]
    [Description("Call this before writing UI code or a page in the product's look. Reads the project's design system from its repository (Design › Overview and Tokens): its tier and headline, the design files (tokens, rules, logo, screens) and the checks that fail, each with its story key when one is open. Pass repo (the address of the repository you are working in) and, when it is the project's own repository, you get file paths only; for another repository, or with contents true, you also get the role map, the scales, the tokens CSS and the README (over 8 KB: its start and its headings, readme_truncated true). With no reading it says why (no repository, no manifest with the setup prompt, unreadable, not read yet) as a normal answer. It says when the copy is stale or the repository can't be reached. It fails with design_disabled when the project has Design off.")]
    public async Task<CallToolResult> DesignSystem(
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("The repository you are working in, as a clone address or web address. When it is the project's own, the answer has file paths and no CSS.")] string? repo = null,
        [Description("True to also get the role map, scales, tokens CSS and README of the project's own repository.")] bool? contents = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);
        var openUrl = $"{(await support.BaseUrlAsync(cancellationToken)).TrimEnd('/')}/p/{Uri.EscapeDataString(resolved.Key)}/design";
        var design = await reads.GetAsync(resolved.Id, cancellationToken);
        var source = design.Source is null ? null : new DesignSystemSource(design.Source.Repo, design.Source.Branch, design.Source.Sha, design.Source.CommittedLabel, design.Source.ReadLabel);
        var status = Camel(design.Status);

        if (design.System is not { } system)
        {
            var result = new DesignSystemResult(resolved.Key, openUrl, status, NoReadingMessage(design), source, design.SetupPrompt);
            return CaptureSupport.Reply(result, $"{resolved.Key}: {result.Message}");
        }

        var same = repo is not null && await IsProjectRepoAsync(repo, design.Source!.RepoUrl, cancellationToken);
        var withContents = contents == true || !same;
        var failing = system.Tiers.SelectMany(t => t.Checks).Where(c => c.State == DesignCheckState.Fail)
            .Select(c => new DesignSystemFailingCheck(c.Id, c.Name, c.Found, c.StoryKey)).ToList();
        var stale = design.Status == DesignSystemStatus.Stale;
        var unreachable = design.Status == DesignSystemStatus.Unreadable;
        var reply = new DesignSystemResult(
            resolved.Key, openUrl, status, ReadingMessage(design), source, null, stale ? true : null, unreachable ? true : null,
            system.Name, system.Tier, system.TierLabel, system.Headline, FilesOf(system), failing,
            withContents ? await ContentsAsync(resolved.Id, system, cancellationToken) : null);
        return CaptureSupport.Reply(reply, $"{system.Name}: {system.TierLabel}. {system.Headline}{(reply.Message is null ? string.Empty : " " + reply.Message)}");
    }

    private static IReadOnlyList<DesignSystemFile> FilesOf(DesignSystemDetailDto system) => [.. system.AgentFiles.Select(f => new DesignSystemFile(f.Label, f.Path))];

    private async Task<bool> IsProjectRepoAsync(string repo, string projectRepoUrl, CancellationToken cancellationToken)
    {
        var given = await TryParseAsync(repo, cancellationToken);
        var own = await TryParseAsync(projectRepoUrl, cancellationToken);
        return given is not null && given == own;
    }

    // One that doesn't parse counts as another repository.
    private async Task<RepoRef?> TryParseAsync(string address, CancellationToken cancellationToken)
    {
        try
        {
            return await addresses.ParseAsync(address, cancellationToken);
        }
        catch (ApiException)
        {
            return null;
        }
    }

    private async Task<DesignSystemContents> ContentsAsync(Guid projectId, DesignSystemDetailDto system, CancellationToken cancellationToken)
    {
        var readme = await reads.ReadmeAsync(projectId, cancellationToken);
        var truncated = readme is not null && Encoding.UTF8.GetByteCount(readme) > ReadmeLimitBytes;
        var text = truncated ? Start(readme!) : readme;
        var headings = truncated ? readme!.Split('\n').Select(l => l.TrimEnd()).Where(l => l.StartsWith('#')).ToList() : null;
        return new DesignSystemContents(
            [.. system.Roles.Select(r => new DesignSystemRole(r.Role, r.Token, r.Light, r.Dark, r.Description))],
            Tokens(system.Scales.Type), Tokens(system.Scales.Space), Tokens(system.Scales.Radius), Tokens(system.Scales.Shadow),
            system.FontBody, system.FontMono, system.TokensCss, text, truncated, headings);
    }

    private static IReadOnlyList<DesignSystemScaleToken> Tokens(IReadOnlyList<DesignScaleTokenDto> tokens) => [.. tokens.Select(t => new DesignSystemScaleToken(t.Token, t.Value))];

    // The first 8 KB, cut at a character.
    private static string Start(string text)
    {
        var builder = new StringBuilder();
        var bytes = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > ReadmeLimitBytes)
            {
                break;
            }

            builder.Append(rune.ToString());
        }

        return builder.ToString();
    }

    private static string NoReadingMessage(DesignSystemDto design) => design.Status switch
    {
        DesignSystemStatus.NoRepository => "This project has no repository set, so there is no design system to read. Set one in Settings › General.",
        DesignSystemStatus.NotRead => "ShipLean hasn't read the repository yet. Try again in a few minutes.",
        DesignSystemStatus.NoManifest => "The repository has no design system manifest. Setup prompt: see setup_prompt.",
        DesignSystemStatus.Broken => $"{design.Problem?.Message} There is no earlier reading. See setup_prompt.",
        _ => "ShipLean can't reach the repository and has no earlier reading of it.",
    };

    private static string? ReadingMessage(DesignSystemDto design) => design.Status switch
    {
        DesignSystemStatus.Stale => $"{design.Problem?.Message} This is the last good reading, so it may be out of date.",
        DesignSystemStatus.Unreadable => "ShipLean can't reach the repository now. This is the last reading, so it may be out of date.",
        _ => null,
    };

    private static string Camel(DesignSystemStatus status) => char.ToLowerInvariant(status.ToString()[0]) + status.ToString()[1..];
}
