using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Agent;

// Parses a design agent's final text (C5): Markdown, then one fenced ```shiplean-design-reply block holding DesignAgentReply JSON. It never throws: text it cannot use
// fails with a reason that is shown on the batch, and a reply past a limit is a refusal, never a cut. Whether each comment id was sent in the batch is the applier's to say.
public static class DesignReplyParser
{
    public const string BlockTag = "shiplean-design-reply";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // failure says why the text was refused (shown on the batch); it is null on success.
    public static bool TryParse(string text, [NotNullWhen(true)] out DesignAgentReply? reply, [NotNullWhen(false)] out string? failure)
    {
        reply = null;
        failure = DesignFencedBlock.Find(text, BlockTag, out var block);
        if (failure is not null)
        {
            return false;
        }

        if (block is null)
        {
            failure = $"The agent's turn ended without a {BlockTag} block.";
            return false;
        }

        failure = Read(block, out reply);
        return failure is null;
    }

    private static string? Read(string json, out DesignAgentReply? reply)
    {
        reply = null;
        RawReply? raw;
        try
        {
            raw = JsonSerializer.Deserialize<RawReply>(json, Json);
        }
        catch (JsonException error)
        {
            return $"The {BlockTag} block is not valid JSON: {error.Message}";
        }

        if (raw?.Replies is null)
        {
            return $"The {BlockTag} block needs a replies list.";
        }

        if (raw.Replies.Count > DesignReviewLimits.BatchItems)
        {
            return $"replies has {raw.Replies.Count} entries, past the {DesignReviewLimits.BatchItems} limit.";
        }

        var items = new List<DesignAgentReplyItem>();
        for (var i = 0; i < raw.Replies.Count; i++)
        {
            var item = raw.Replies[i];
            if (item?.Comment is not { } comment || comment == Guid.Empty || item.Changed is not { } changed)
            {
                return $"replies[{i}] needs a comment id and changed (true or false).";
            }

            var text = item.Reply?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                return $"replies[{i}] needs a reply.";
            }

            if (text.Length > DesignReviewLimits.CommentBody)
            {
                return $"replies[{i}] is {text.Length} characters, past the {DesignReviewLimits.CommentBody} limit.";
            }

            if (items.Any(x => x.Comment == comment))
            {
                return $"replies[{i}] answers comment {comment} a second time.";
            }

            items.Add(new DesignAgentReplyItem(comment, changed, text));
        }

        reply = new DesignAgentReply(items, raw.Summary);
        return null;
    }

    private sealed record RawReply(IReadOnlyList<RawItem?>? Replies, string? Summary);

    private sealed record RawItem(Guid? Comment, bool? Changed, string? Reply);
}
