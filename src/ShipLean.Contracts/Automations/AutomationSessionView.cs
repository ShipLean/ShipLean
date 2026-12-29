namespace ShipLean.Contracts.Automations;

// What an agent session shows of the automation that started it. Result is null while the run has not finished.
public sealed record AutomationSessionView(bool StateLocked, AutomationResultDto? Result);
