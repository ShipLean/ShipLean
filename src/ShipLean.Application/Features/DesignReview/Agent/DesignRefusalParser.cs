using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace ShipLean.Application.Features.DesignReview.Agent;

// Parses agent-relay's refusal (C5): a fenced ```shiplean-design-refusal block holding { "reason": "notAllowed", "message": "<sentence to show>" }. It never throws. Only a text that is exactly
// that block on its own (three lines) is a refusal; any other text is not (failure stays null); a block that is not usable is not one either, and says why.
public static class DesignRefusalParser
{
    public const string BlockTag = "shiplean-design-refusal";
    public const string NotAllowed = "notAllowed";
    public const int MaxMessage = 2000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool TryParse(string text, [NotNullWhen(true)] out string? message, out string? failure)
    {
        message = null;
        failure = null;
        // Only the relay's own refusal counts: the whole text is exactly the three-line fence, so an agent's text that quotes one (page text can steer it to) is its turn, not a refusal.
        var lines = text.Trim().Split('\n');
        if (lines.Length != 3 || lines[0].TrimEnd() != $"```{BlockTag}" || lines[2].TrimEnd() != "```")
        {
            return false;
        }

        var block = lines[1];

        RawRefusal? raw;
        try
        {
            raw = JsonSerializer.Deserialize<RawRefusal>(block, Json);
        }
        catch (JsonException error)
        {
            failure = $"The {BlockTag} block is not valid JSON: {error.Message}";
            return false;
        }

        if (raw?.Reason != NotAllowed)
        {
            failure = $"The {BlockTag} block needs the reason {NotAllowed}.";
            return false;
        }

        var sentence = raw.Message?.Trim();
        if (string.IsNullOrEmpty(sentence))
        {
            failure = $"The {BlockTag} block needs a message.";
            return false;
        }

        if (sentence.Length > MaxMessage)
        {
            failure = $"The {BlockTag} message is {sentence.Length} characters, past the {MaxMessage} limit.";
            return false;
        }

        message = sentence;
        return true;
    }

    private sealed record RawRefusal(string? Reason, string? Message);
}
