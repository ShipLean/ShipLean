using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;

namespace ShipLean.Application.Features.AgentDispatch;

// Starts the agent of the run a move claimed. Which move fires an automation is decided in that move's transaction
// (IStateLocks); this only starts what was claimed, after the commit. The bus is in process and not durable: a claim lost
// between commit and this handler stops holding the item after a few minutes.
// Only a WorkItemUpdated whose fields include the state counts: every state change publishes one (a column drag too).
public sealed class AgentTrigger(IAutomationStarter starter)
{
    public Task HandleAsync(ProjectEvent projectEvent, CancellationToken cancellationToken = default)
        => projectEvent is WorkItemUpdated updated && updated.Fields.Contains("state")
            ? starter.StartForItemAsync(updated.Id, cancellationToken)
            : Task.CompletedTask;
}
