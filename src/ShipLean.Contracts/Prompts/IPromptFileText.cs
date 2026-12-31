namespace ShipLean.Contracts.Prompts;

public interface IPromptFileText
{
    // The file's text as the agent reads it: agent sections filtered in Markdown files only.
    string For(PromptFile file, string agent);
}
