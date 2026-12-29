namespace ShipLean.Contracts.Automations;

// Finishes a run whose session ended, went stale, was stopped, or that expired. Safe to call twice.
public interface IAutomationSettler
{
    Task SettleForSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task SettleAsync(Guid runId, CancellationToken cancellationToken = default);
}
