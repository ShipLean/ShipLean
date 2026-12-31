using System.Text.Json;
using Agoda.IoC.Core;
using ModelContextProtocol.Protocol;
using ShipLean.Contracts;
using ShipLean.Contracts.Backlog;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Transport;

namespace ShipLean.WebApi.Features.Mcp.Tools.Capture;

// What the capture and refine tools share: the instance's base URL for open_url, resolving an agent's words into ids, and the tool result shape.
[RegisterPerRequest]
public sealed class CaptureSupport(ICurrentRequest request, AgentBaseUrl baseUrl, ItemResolver items, SprintResolver sprints, ProjectResolver projects, ITokenEstimates estimates)
{
    public const int MaxItems = BulkLimits.MaxRows;

    public async Task<string> BaseUrlAsync(CancellationToken cancellationToken)
        => (await baseUrl.ReadAsync(cancellationToken)).Issuer;

    // The agent authorization this call runs under, or null for a caller that has none (the gateway).
    public Guid? AgentAuthorizationId()
        => Guid.TryParse(request.User?.FindFirst(AgentClaims.AuthorizationClaim)?.Value, out var id) ? id : null;

    // The project an item key belongs to (its key prefix), for the result's `project` and open_url.
    public Task<ResolvedProject> ProjectOfAsync(ResolvedItem item, CancellationToken cancellationToken)
        => projects.ResolveAsync(item.Key[..item.Key.IndexOf('-')], forWrite: true, cancellationToken);

    public static CallToolResult Reply(McpResult result, string summary)
        => McpToolResult.Of(JsonSerializer.SerializeToElement(result, result.GetType()), summary);

    // Matches the letters of the text, lower-cased, against each type's enum name or display name ("User Story", "Action item").
    public static WorkItemTypeId ParseType(string? text, string field)
    {
        var wanted = LettersOnly(text);
        foreach (var type in Enum.GetValues<WorkItemTypeId>())
        {
            if (wanted.Length > 0 && (wanted == LettersOnly(type.ToString()) || wanted == LettersOnly(WorkItemTypeRules.Name(type))))
            {
                RequireNotHidden(type, field);
                return type;
            }
        }

        throw ApiException.Validation($"\"{text}\" is not a work item type: use epic, feature, story, bug, action or task.", field);
    }

    private static void RequireNotHidden(WorkItemTypeId type, string field)
    {
        if (WorkItemTypeRules.IsHidden(type))
        {
            throw ApiException.Validation(WorkItemTypeRules.NotByHandMessage(type), field);
        }
    }

    private static string LettersOnly(string? text)
        => new string((text ?? string.Empty).Where(char.IsLetter).ToArray()).ToLowerInvariant();

    public static string TypeName(WorkItemTypeId type) => type.ToString().ToLowerInvariant();

    // Whether the item asks for a sprint: "none" and a blank value ask for no sprint.
    public static bool NamesSprint(CaptureItem item)
        => !string.IsNullOrWhiteSpace(item.Sprint) && !NameMatcher.Same(item.Sprint.Trim(), "none");

    public async Task<PlannedItem> PlanAsync(CaptureItem item, ResolvedProject project, int index, CancellationToken cancellationToken)
    {
        var at = $"items[{index}]";
        var type = ParseType(item.Type, $"{at}.type");
        if (string.IsNullOrWhiteSpace(item.Title))
        {
            throw ApiException.Validation("Every item needs a title.", $"{at}.title");
        }

        ResolvedItem? parent = string.IsNullOrWhiteSpace(item.Parent)
            ? null
            : await items.ResolveAsync(item.Parent, ProjectRole.Member, project.Id, $"{at}.parent", cancellationToken);
        ResolvedSprint? sprint = NamesSprint(item)
            ? await sprints.ResolveAsync(project.Id, item.Sprint!, $"{at}.sprint", cancellationToken)
            : null;
        return new PlannedItem(
            type, item.Title.Trim(), item.Description, [.. item.AcceptanceCriteria ?? []], item.ReproSteps, item.Severity, item.Points,
            [.. item.Tags ?? []], item.Priority, parent?.Id, parent?.Key, sprint?.Id, sprint?.Name, item.FoundBeforeRelease == true,
            EstimateArgument.Tokens(item.Estimate, $"{at}.estimate"));
    }

    public static WorkItemCreate ToCreate(Guid projectId, PlannedItem item) => new(projectId, item.Type, item.Title, item.ParentId, item.SprintId, new WorkItemChanges
    {
        Description = item.Description is null ? null : new FieldSet<string>(item.Description),
        AcceptanceCriteria = item.AcceptanceCriteria.Count == 0 ? null : new FieldSet<IReadOnlyList<ChecklistItem>>([.. item.AcceptanceCriteria.Select(text => new ChecklistItem(text, false))]),
        ReproSteps = item.ReproSteps is null ? null : new FieldSet<string>(item.ReproSteps),
        Severity = item.Severity is null ? null : new FieldSet<int?>(item.Severity),
        FoundBeforeRelease = item.FoundBeforeRelease ? new FieldSet<bool>(true) : null,
        Points = item.Points is null ? null : new FieldSet<decimal?>(item.Points),
        EstimateTokens = item.EstimateTokens is null ? null : new FieldSet<long?>(item.EstimateTokens),
        Tags = item.Tags.Count == 0 ? null : new FieldSet<IReadOnlyList<string>>(item.Tags),
        Priority = item.Priority is null ? null : new FieldSet<int>(item.Priority.Value),
    });

    public async Task<CaptureResult> CreatedAsync(ResolvedProject project, IReadOnlyList<PlannedItem> planned, IReadOnlyList<WriteOutcome> outcomes, CancellationToken cancellationToken)
    {
        var url = await BaseUrlAsync(cancellationToken);
        var written = await estimates.ForAsync(project.Id, [.. outcomes.Select(o => o.Written!.Id)], cancellationToken);
        var created = outcomes.Select((outcome, i) =>
        {
            var key = outcome.Written!.Key;
            return new CreatedItem(key, planned[i].Title, TypeName(planned[i].Type), McpOpenUrls.WorkItem(url, project.Key, key), McpEstimate.From(written?[outcome.Written.Id]));
        }).ToList();
        return new CaptureResult(project.Key, created.Count == 1 ? created[0].OpenUrl : McpOpenUrls.Backlog(url, project.Key, "stories"), created);
    }
}
