using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Inspection;

namespace ShipLean.Application.Features.Inspection.Settings;

// A project's Inspection settings. They answer while the project is off (an admin turns Inspection on here); only the instance switch hides them.
public sealed class InspectionSettingsService(InspectionGate gate, InspectionProjectStore store) : IInspectionProjectSettings
{
    public async Task<InspectionProjectSettingsDto?> FindAsync(string projectKey, CancellationToken ct)
        => gate.IsInstanceOn ? await GetAsync(projectKey, ct) : null;

    public async Task<InspectionProjectSettingsDto> GetAsync(string projectKey, CancellationToken ct)
    {
        var options = gate.Instance;
        return Dto(await store.GetAsync(projectKey, ProjectRole.Member, ct), options);
    }

    public Task CheckAsync(string projectKey, InspectionProjectSettingsDto request, CancellationToken ct) => MergeAsync(projectKey, request, ct);

    public async Task<InspectionProjectSettingsDto> PutAsync(string projectKey, InspectionProjectSettingsDto request, CancellationToken ct)
    {
        var options = gate.Instance;
        var saved = await MergeAsync(projectKey, request, ct);
        await store.SaveAsync(saved, ct);
        return Dto(saved, options);
    }

    private async Task<InspectionProjectStore.ProjectSettings> MergeAsync(string projectKey, InspectionProjectSettingsDto request, CancellationToken ct)
    {
        _ = gate.Instance;
        var current = await store.GetAsync(projectKey, ProjectRole.Admin, ct);
        var saved = current with
        {
            Enabled = request.Enabled,
            ShowContent = request.ShowContent,
            TenantOverride = Clean(request.TenantOverride),
            SelectorOverride = Clean(request.SelectorOverride),
        };
        if (saved.SelectorOverride is { } selector && !selector.StartsWith('{'))
        {
            throw ApiException.Validation("The selector must be a stream selector in braces.", "selectorOverride");
        }
        return saved;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static InspectionProjectSettingsDto Dto(InspectionProjectStore.ProjectSettings s, InspectionOptions options)
        => new(s.Enabled, s.ShowContent, s.TenantOverride, s.SelectorOverride, options.Store == InspectionOptionsReader.ClickHouse ? "clickhouse" : "tempoLoki");
}
