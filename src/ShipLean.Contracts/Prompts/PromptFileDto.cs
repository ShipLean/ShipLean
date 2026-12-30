namespace ShipLean.Contracts.Prompts;

// Bytes is the text's UTF-8 size and SizeLabel how it reads ("12.3 KB").
public sealed record PromptFileDto(string Name, string Text, int Bytes, string SizeLabel);
