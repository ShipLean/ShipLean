namespace ShipLean.Contracts.Prompts;

// The version a caller read as in use before saving (C2): a custom version number, or null for the built-in.
// BuiltIn, when given, is the built-in the caller read, by its PromptVersionRef name.
public sealed record PromptBase(int? Version, string? BuiltIn = null);
