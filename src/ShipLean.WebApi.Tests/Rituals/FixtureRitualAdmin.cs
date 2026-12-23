using System.Text.Json;
using System.Text.Json.Serialization;
using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport.Rituals;

namespace ShipLean.WebApi.Tests.Rituals;

// IRitualAdmin for RitualsApiShapeTests: answers the form and the preview with their pinned fixtures and a create with the pinned id, after the
// same access and gate checks as the real service, so the routes and wire shapes stay pinned without a database row. The real service is
// tested by RitualAdminApiTests.
public sealed class FixtureRitualAdmin(IProjectAccess access, IRitualsGate gate) : IRitualAdmin
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    public async Task<RitualFormDto> FormAsync(Guid projectId, Guid? ritualId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        var form = RitualFixtures.Read("ritual-form.json").Deserialize<RitualFormDto>(Options)!;
        return ritualId is null ? form with { Ritual = null } : form;
    }

    public async Task<RitualSchedulePreviewDto> PreviewAsync(Guid projectId, RitualSchedule schedule, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        return RitualFixtures.Read("ritual-schedule-preview.json").Deserialize<RitualSchedulePreviewDto>(Options)!;
    }

    public Task<RitualSchedulePreviewDto> CheckNewAsync(Guid projectId, RitualPutDto body, CancellationToken cancellationToken)
        => PreviewAsync(projectId, body.Schedule, cancellationToken);

    public async Task<RitualCreatedDto> CreateAsync(Guid projectId, RitualPutDto body, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        return new RitualCreatedDto(new Guid("0193e000-0000-7000-8000-000000000002"));
    }

    public async Task UpdateAsync(Guid projectId, Guid ritualId, RitualPutDto body, CancellationToken cancellationToken)
        => await RequireAsync(projectId, cancellationToken);

    public async Task SetEnabledAsync(Guid projectId, Guid ritualId, bool enabled, CancellationToken cancellationToken)
        => await RequireAsync(projectId, cancellationToken);

    private async Task RequireAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }
}
