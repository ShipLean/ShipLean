using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Core;

namespace ShipLean.Application.WorkItems.Estimates;

// An estimate as a prompt or the demo's data names it: its own, else the sum under it (marked Σ); null when not estimated.
public static class TokenLabel
{
    public static string? Of(TokenEstimateDto estimate) => estimate switch
    {
        { Own: { } own } => TokenFormat.Format(own),
        { ChildSum: { } sum } => $"Σ{TokenFormat.Format(sum)}",
        _ => null,
    };
}
