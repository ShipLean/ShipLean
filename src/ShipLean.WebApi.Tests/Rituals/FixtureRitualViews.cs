using System.Text.Json;
using System.Text.Json.Serialization;
using ShipLean.Application.Features.Rituals.Views;
using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport.Rituals;

namespace ShipLean.WebApi.Tests.Rituals;

// IRitualViews for RitualsApiShapeTests: answers each read with its pinned fixture, after the same access and gate checks as the real views, so
// the routes, the access rule and the wire shapes stay pinned to DtoFixtures/rituals without a database row for every label. The real views are
// tested by the tests in Rituals/Views.
public sealed class FixtureRitualViews(IProjectAccess access, IRitualsGate gate) : IRitualViews
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    public async Task<RitualListDto> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return Read<RitualListDto>("ritual-list.json");
    }

    public async Task<RitualMarkDto> MarkAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return Read<RitualMarkDto>("ritual-mark.json");
    }

    public async Task<RitualDto> GetAsync(Guid projectId, Guid ritualId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return Read<RitualDto>("ritual.json");
    }

    public async Task<RitualRunsDto> RunsAsync(Guid projectId, Guid ritualId, Guid? before, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return Read<RitualRunsDto>("ritual-runs.json");
    }

    public async Task<RitualRunDetailDto> RunAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return Read<RitualRunDetailDto>("ritual-run.json");
    }

    public async Task SeenAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
        => await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);

    public async Task ReplyAsync(Guid projectId, Guid ritualId, Guid runId, string text, CancellationToken cancellationToken)
        => await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);

    public async Task StopAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
        => await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);

    private static T Read<T>(string file) => RitualFixtures.Read(file).Deserialize<T>(Options)!;

    private async Task RequireAsync(Guid projectId, ProjectRole role, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, role, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }
}
