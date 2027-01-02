namespace ShipLean.Application.Features.Prompts.Reads;

// A prompt's version in use, as far as the waiting rule needs it.
internal sealed record PromptMarkRow(string Prompt, string BaseHash, string? KeptBuiltInHash);
