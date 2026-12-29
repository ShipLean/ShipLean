using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// TODO: finishes nothing. The real settler replaces it: it ends the run and moves the item to the state the agent named.
public sealed class AutomationSettler : IAutomationSettler
{
    public Task SettleForSessionAsync(Guid sessionId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task SettleAsync(Guid runId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
