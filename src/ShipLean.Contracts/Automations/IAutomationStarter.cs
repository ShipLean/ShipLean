namespace ShipLean.Contracts.Automations;

// Starts one claimed run now. Safe to call twice.
public interface IAutomationStarter
{
    Task StartAsync(Guid runId, CancellationToken cancellationToken = default);

    Task StartForItemAsync(Guid workItemId, CancellationToken cancellationToken = default);
}
