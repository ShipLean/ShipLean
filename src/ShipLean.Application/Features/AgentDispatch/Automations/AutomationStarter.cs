using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// TODO: starts nothing. The real starter replaces it: it opens the agent session for a claimed run.
public sealed class AutomationStarter : IAutomationStarter
{
    public Task StartAsync(Guid runId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task StartForItemAsync(Guid workItemId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
