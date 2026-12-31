using System.Text;
using ShipLean.Application.Features.Prompts.Sections;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Files;

// What an agent is told about a prompt's files (C7). Blocks start at "## Files"; ResolvedPrompt.WithFiles puts them after the text.
public static class PromptFilesBlock
{
    private const string Heading = "## Files\n\n";
    private const int MinimumFence = 3;

    // For an agent with the prompt_file tool. agent is null unless the prompt was served for an agent the caller named.
    public static string List(
        string? projectKey, PromptKey key, PromptVersionRef version, string? itemKey, string? agent, IReadOnlyList<PromptFile> files)
    {
        if (files.Count == 0)
        {
            return string.Empty;
        }

        var block = new StringBuilder(Heading).Append("Open a file at the step that needs it, with the `prompt_file` tool of the ShipLean MCP server: ");
        if (projectKey is not null)
        {
            block.Append("project `").Append(projectKey).Append("`, ");
        }

        block.Append("prompt `").Append(PromptKeys.ToWire(key)).Append("`, version `").Append(version).Append('`');
        if (itemKey is not null)
        {
            block.Append(", item `").Append(itemKey).Append('`');
        }

        if (agent is not null)
        {
            block.Append(", agent `").Append(agent).Append('`');
        }

        block.Append(" and the file's name.\n\n");
        foreach (var file in files)
        {
            block.Append("- `").Append(file.Name).Append("` (").Append(PromptFileSize.Label(Encoding.UTF8.GetByteCount(file.Text))).Append(")\n");
        }

        return block.Append("\nIf the tool is missing or fails, stop and say so. Don't go on without the file.").ToString();
    }

    // For an agent with no such tool: the files' text itself.
    public static string Inline(IReadOnlyList<PromptFile> files, string agent)
    {
        if (files.Count == 0)
        {
            return string.Empty;
        }

        var block = new StringBuilder(Heading).Append("The files this prompt names. Where a step says to read one, read it here.");
        foreach (var file in files)
        {
            var text = TextFor(file, agent);
            var fence = new string('`', Math.Max(MinimumFence, LongestBackticks(text) + 1));
            block.Append("\n\n### ").Append(file.Name).Append("\n\n").Append(fence).Append('\n').Append(text);
            if (!text.EndsWith('\n'))
            {
                block.Append('\n');
            }

            block.Append(fence);
        }

        return block.ToString();
    }

    // Agent sections are filtered in Markdown files only: a tag in a script is part of the script.
    public static string TextFor(PromptFile file, string agent)
        => file.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? AgentSections.Filter(file.Text, agent) : file.Text;

    private static int LongestBackticks(string text)
    {
        var longest = 0;
        var run = 0;
        foreach (var character in text)
        {
            run = character == '`' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        return longest;
    }
}
