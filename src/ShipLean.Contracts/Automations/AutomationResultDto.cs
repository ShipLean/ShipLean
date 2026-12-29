namespace ShipLean.Contracts.Automations;

// What a finished automation did with the item, as one sentence on its session. Ok is false when something needs a person's look.
public sealed record AutomationResultDto(bool Ok, string Text);
