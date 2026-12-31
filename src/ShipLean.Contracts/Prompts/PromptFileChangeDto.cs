namespace ShipLean.Contracts.Prompts;

// Added and Removed count lines.
public sealed record PromptFileChangeDto(string Name, PromptFileChange Change, string Patch, int Added, int Removed);
