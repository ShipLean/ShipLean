using System.Text;
using Markdig;
using Markdig.Syntax;

namespace ShipLean.Application.Features.DesignReview.Agent;

// The fenced block of one tag in an agent's text, found by Markdown rules (so a fence quoted inside another block does not count). Exactly one is allowed.
internal static class DesignFencedBlock
{
    // The whole text, in UTF-8 bytes, checked before any parsing.
    public const int MaxTextBytes = 256 * 1024;

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Build();

    // Returns why the text cannot be read (too long, too deep, or more than one block of the tag), else null. content is the one block's text, or null when there is none.
    public static string? Find(string text, string tag, out string? content)
    {
        content = null;
        var bytes = Encoding.UTF8.GetByteCount(text);
        if (bytes > MaxTextBytes)
        {
            return $"The text is {bytes} bytes, past the {MaxTextBytes} limit.";
        }

        MarkdownDocument document;
        try
        {
            document = Markdig.Markdown.Parse(text, Pipeline);
        }
        catch (ArgumentException)
        {
            return "The text is nested too deeply to read.";
        }

        var blocks = document.Descendants<FencedCodeBlock>().Where(b => string.Equals(b.Info, tag, StringComparison.Ordinal)).ToList();
        if (blocks.Count > 1)
        {
            return $"The text has {blocks.Count} {tag} blocks; it needs one.";
        }

        content = blocks.Count == 1 ? blocks[0].Lines.ToString() : null;
        return null;
    }
}
