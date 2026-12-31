using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature.Runs;

// TODO: a stand-in until the gate reads the Feature's retro analyses: no demo is ever ready and a release starts nothing.
public sealed class FeatureDemoGate : IFeatureDemoGate
{
    public const string WaitingMessage = "Waiting for this Feature's retro analysis. Ask an agent to run it. The demo starts by itself when the analysis is saved.";
    public const string RequesterLeftMessage = SprintDemoGate.RequesterLeftMessage;

    public Task<bool> IsReadyAsync(Guid featureId, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task ReleaseAsync(Guid projectId, Guid featureId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
