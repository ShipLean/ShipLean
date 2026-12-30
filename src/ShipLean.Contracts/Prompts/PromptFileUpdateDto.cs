namespace ShipLean.Contracts.Prompts;

// A file of a built-in update. NeedsYou is null when it applies cleanly.
public sealed record PromptFileUpdateDto(string Name, PromptFileChange Change, string Patch, int Added, int Removed, PromptFileNeedsYou? NeedsYou);
