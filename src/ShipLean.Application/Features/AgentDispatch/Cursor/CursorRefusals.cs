using System.Text.Json;
using System.Text.RegularExpressions;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Reads a Cursor refusal into a kind: 401 and 403 are Auth, 409 is Duplicate, any 429 is Capacity, no answer or a 502 or 504 is Transient,
// and an answer whose error message names a limit as a whole word is Capacity only when it is a 4xx or a 503. Any other 5xx is never
// Capacity whatever its body says (a 500 is Other, 502 and 504 come from gateways), so a crashed server is not read as a full pool.
// Anything else is Other. A 413 or a "size limit" or "length limit" phrase is a request that is too big, never Capacity. The message is the JSON "message" or "error" field when the body is
// JSON, else the raw body, and links are ignored, so a JSON key or a link such as ".../limits" does not count.
public sealed partial class CursorRefusals : ICursorRefusals
{
    [GeneratedRegex(@"\b(workers?|capacity|concurren(t|cy)|quota|limits?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LimitWords();

    [GeneratedRegex(@"\b(size|length)\s+limits?\b", RegexOptions.IgnoreCase)]
    private static partial Regex SizeLimit();

    [GeneratedRegex(@"https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Link();

    public CursorRefusalKind Classify(int? status, string body)
    {
        if (status is null)
        {
            return CursorRefusalKind.Transient;
        }

        if (status is 401 or 403)
        {
            return CursorRefusalKind.Auth;
        }

        if (status == 409)
        {
            return CursorRefusalKind.Duplicate;
        }

        if (status == 429)
        {
            return CursorRefusalKind.Capacity;
        }

        var message = Link().Replace(MessageOf(body), " ");
        var keywordStatus = status is >= 400 and < 500 || status == 503;
        if (keywordStatus && status != 413 && !SizeLimit().IsMatch(message) && LimitWords().IsMatch(message))
        {
            return CursorRefusalKind.Capacity;
        }

        return status is 502 or 503 or 504 ? CursorRefusalKind.Transient : CursorRefusalKind.Other;
    }

    private static string MessageOf(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                return FieldText(doc.RootElement, "message") ?? FieldText(doc.RootElement, "error") ?? body;
            }
        }
        catch (JsonException)
        {
            return body;
        }

        return body;
    }

    // A string field, or for an object field (such as {"error":{"message":"..."}}) its own message or error.
    private static string? FieldText(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Object => FieldText(value, "message") ?? FieldText(value, "error"),
            _ => null,
        };
    }
}
