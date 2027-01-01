using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Mcp.Planning.Lessons;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Retros;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Tools.Retros;

[McpServerToolType]
internal sealed class RetroTools(ItemResolver items, ProjectResolver projects, SprintResolver sprints, IProjectAccess access, CaptureSupport support, IRetroLog log, FeatureKind features, ISprintsGate gate)
{
    [McpServerTool(Name = "log_retrospective"), McpScope(McpScopes.Write)]
    [Description(RetroDescriptions.LogRetrospective)]
    public async Task<CallToolResult> LogRetrospective(
        [Description("The key of the work item this retrospective is about, such as SHIP-12.")] string item,
        [Description("What went well.")] IReadOnlyList<RetroPointInput>? went_well = null,
        [Description("What went badly. Give each point a root_cause.")] IReadOnlyList<RetroBadPointInput>? went_badly = null,
        [Description("What can be improved.")] IReadOnlyList<RetroPointInput>? improve = null,
        [Description("What came up that the plan did not foresee.")] IReadOnlyList<RetroPointInput>? not_in_plan = null,
        [Description("Your raw failure log.")] RetroFailureLogInput? failure_log = null,
        [Description("The keys of the items you compiled this retrospective from, when you are the conductor.")] IReadOnlyList<string>? compiled_from = null,
        [Description("True when you log before the work is finished.")] bool? partial = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(item, ProjectRole.Member, cancellationToken: cancellationToken);
        var project = await support.ProjectOfAsync(resolved, cancellationToken);
        await access.RequireAsync(resolved.ProjectId, ProjectRole.Member, cancellationToken);

        var compiled = new List<Guid>();
        foreach (var key in compiled_from ?? [])
        {
            compiled.Add(await CompiledAsync(key, resolved.ProjectId, cancellationToken));
        }

        var request = new RetroLogRequest(
            resolved.ProjectId, resolved.Id, Points(went_well), BadPoints(went_badly), Points(improve), Points(not_in_plan),
            new RetroFailureLogDto(failure_log?.Blockers ?? [], failure_log?.AssumptionsDisproved ?? [], failure_log?.Friction ?? []),
            compiled, partial ?? false);
        var logged = await log.LogAsync(request, cancellationToken);

        var result = new LogRetrospectiveResult(
            project.Key, McpOpenUrls.WorkItem(await support.BaseUrlAsync(cancellationToken), project.Key, resolved.Key), logged.RetroId, logged.Item.Key,
            Name(logged.Role), logged.PointsAdded, Name(logged.ThemeMode), [.. logged.Themes.Select(Theme)], logged.Warnings);
        return PlanningReply.Of(result, $"Logged {logged.PointsAdded} retrospective points on {logged.Item.Key}.");
    }

    [McpServerTool(Name = "list_retrospectives"), McpScope(McpScopes.Read)]
    [Description(RetroDescriptions.ListRetrospectives)]
    public async Task<CallToolResult> ListRetrospectives(
        [Description("The project key, such as SHIP. Leave out for the most recent project.")] string? project = null,
        [Description("current, next, or a sprint name. Refused with sprints_disabled in a project with sprints off.")] string? sprint = null,
        [Description("A Feature's key: only points about that Feature.")] string? feature = null,
        [Description("went_well, went_badly, improve or not_in_plan.")] string? category = null,
        [Description("A theme name.")] string? theme = null,
        [Description("Only points logged on or after this date (yyyy-MM-dd).")] string? since = null,
        [Description("true: only points that still need a decision. Went well points are left out.")] bool? undecided = null,
        [Description("true: only points whose retro has no sprint. Not with sprint.")] bool? no_sprint = null,
        CancellationToken cancellationToken = default)
    {
        var resolvedProject = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        await access.RequireAsync(resolvedProject.Id, ProjectRole.Member, cancellationToken);
        if (no_sprint == true && !string.IsNullOrWhiteSpace(sprint))
        {
            throw ApiException.Validation("no_sprint and sprint cannot be combined.", "no_sprint");
        }

        if (!string.IsNullOrWhiteSpace(sprint))
        {
            await gate.RequireEnabledAsync(resolvedProject.Id, cancellationToken);
        }

        var resolvedSprint = string.IsNullOrWhiteSpace(sprint) ? null : await sprints.ResolveAsync(resolvedProject.Id, sprint, cancellationToken: cancellationToken);
        var resolvedFeature = string.IsNullOrWhiteSpace(feature) ? null : await items.ResolveAsync(feature, ProjectRole.Member, resolvedProject.Id, "feature", cancellationToken);
        if (resolvedFeature is not null && !await features.IsFeatureAsync(resolvedFeature.Id, cancellationToken))
        {
            throw ApiException.Validation($"{resolvedFeature.Key} is not a Feature. Give the key of a Feature.", "feature");
        }

        var listed = await log.ListAsync(
            new RetroListRequest(resolvedProject.Id, resolvedSprint?.Id, resolvedFeature?.Id, ParseCategory(category), string.IsNullOrWhiteSpace(theme) ? null : theme, ParseSince(since), undecided == true, no_sprint == true),
            cancellationToken);

        var truncated = listed.Truncated;
        var points = listed.Points;
        var result = new ListRetrospectivesResult(
            resolvedProject.Key, McpOpenUrls.Retros(await support.BaseUrlAsync(cancellationToken), resolvedProject.Key),
            [.. points.Select(Line)], Name(listed.ThemeMode), [.. listed.Themes.Select(Theme)], truncated);
        return PlanningReply.Of(result, $"{points.Count} retrospective points in {resolvedProject.Key}{(truncated ? " (the newest 200 of more)" : string.Empty)}.");
    }

    // A compiled_from key must be an item of the project: an unknown key or one from another project is a validation error on that argument.
    private async Task<Guid> CompiledAsync(string key, Guid projectId, CancellationToken cancellationToken)
    {
        try
        {
            return (await items.ResolveAsync(key, ProjectRole.Member, projectId, "compiled_from", cancellationToken)).Id;
        }
        catch (ApiException ex) when (ex.Code == ApiErrorCodes.NotFound)
        {
            throw ApiException.Validation($"{key} is not an item in this project.", "compiled_from");
        }
    }

    private static IReadOnlyList<RetroLogPoint> Points(IReadOnlyList<RetroPointInput>? points)
        => [.. (points ?? []).Select(p => new RetroLogPoint(p.Text ?? string.Empty, p.Theme, StrayRootCause(p)))];

    // root_cause is advertised on went_badly points only. A stray one on another category is caught here and refused.
    private static string? StrayRootCause(RetroPointInput point)
        => point.Stray is { } stray && stray.ContainsKey("root_cause")
            ? throw ApiException.Validation("root_cause is only for went_badly points.", "root_cause")
            : null;

    private static IReadOnlyList<RetroLogPoint> BadPoints(IReadOnlyList<RetroBadPointInput>? points)
        => [.. (points ?? []).Select(p => new RetroLogPoint(p.Text ?? string.Empty, p.Theme, p.RootCause))];

    private static RetroThemeLine Theme(RetroThemeRefDto theme) => new(theme.Id, theme.Name, Name(theme.Tone));

    private static RetroPointLine Line(RetroPointDto point)
        => new(point.Id, point.RetroId, Name(point.Category), point.Text, point.RootCause, point.Theme?.Name, point.WorkItem?.Key, point.Sprint?.Name, Name(point.Author.Role), point.Author.AgentName,
            point.Decision is { } decision ? Name(decision) : null, point.Action is { } action ? new RetroActionLine(action.Key, action.State.Name) : null, point.NotNeeded?.Reason);

    private static string Name<T>(T value) where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    private static RetroCategory? ParseCategory(string? text)
        => string.IsNullOrWhiteSpace(text)
            ? null
            : new string(text.Where(char.IsLetter).ToArray()).ToLowerInvariant() switch
            {
                "wentwell" => RetroCategory.WentWell,
                "wentbadly" => RetroCategory.WentBadly,
                "improve" => RetroCategory.Improve,
                "notinplan" => RetroCategory.NotInPlan,
                _ => throw ApiException.Validation($"\"{text}\" is not a category: use went_well, went_badly, improve or not_in_plan.", "category"),
            };

    private static DateOnly? ParseSince(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        if (!DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            throw ApiException.Validation($"\"{text}\" is not a date like 2026-10-31.", "since");
        }
        return date;
    }
}
