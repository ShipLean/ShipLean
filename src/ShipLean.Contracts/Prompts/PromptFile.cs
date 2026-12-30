namespace ShipLean.Contracts.Prompts;

// A file of a prompt (C1). The agent opens it by its name; line ends are stored as "\n".
public sealed record PromptFile(string Name, string Text);
