using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Feature.Runs;

// TODO: a stand-in until a Feature's demo can be started: both ways of asking are refused and nothing is written.
public sealed class FeatureDemoRuns : IFeatureDemoRuns
{
    public const string NotYetMessage = "Feature demos can't be made yet.";

    public Task<FeatureDemoDto> CreateFromButtonAsync(Guid featureId, CancellationToken cancellationToken = default)
        => Task.FromException<FeatureDemoDto>(ApiException.Conflict(NotYetMessage));

    public Task<FeatureDemoHandover> CreateForAgentAsync(Guid featureId, string baseUrl, string agentStamp, Guid? authorizationId, CancellationToken cancellationToken = default)
        => Task.FromException<FeatureDemoHandover>(ApiException.Conflict(NotYetMessage));
}
