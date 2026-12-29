using System.Text.Json;
using ShipLean.Contracts;
using ShipLean.Contracts.Persisted;
using ShipLean.Core;

namespace ShipLean.Application.WorkItems.History;

// The store keeps an estimate as the plain number; wherever a revision is read it shows in short form. Points lines stay as
// they were written.
public static class EstimateHistoryLabels
{
    public static FieldChange Labelled(FieldChange change)
        => change.Field == FieldIds.EstimateTokens ? change with { FromLabel = Label(change.From), ToLabel = Label(change.To) } : change;

    private static string? Label(JsonElement tokens) => tokens.ValueKind == JsonValueKind.Number ? TokenFormat.Format(tokens.GetInt64()) : null;
}
