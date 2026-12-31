namespace ShipLean.Contracts.Prompts;

// FilesBlock is what an agent is told about the prompt's files (C7); empty when there are none.
public sealed record ResolvedPrompt(PromptKey Key, string Text, int? Version, string Agent, string BuiltInHash, string FilesBlock)
{
    // The text after the caller filled its blanks, then the files block: nothing in a file is ever filled in.
    public string WithFiles(string filled) => FilesBlock.Length == 0 ? filled : $"{filled.TrimEnd('\n')}\n\n{FilesBlock}";
}
