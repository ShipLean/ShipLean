namespace ShipLean.Contracts.Prompts;

// Count is the number of prompts waiting on an admin for a built-in change; 0 for everyone else.
public sealed record PromptMarkDto(int Count);
