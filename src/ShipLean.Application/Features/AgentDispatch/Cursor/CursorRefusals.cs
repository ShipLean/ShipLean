using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Reads a Cursor refusal into a kind: 401 and 403 are Auth, 409 is Duplicate, an answer whose body names a limit is Capacity, no answer
// or a 502, 503 or 504 is Transient, and anything else is Other. The body is searched for the limit words, so a 5xx that says
// "concurrent agent limit reached" is Capacity, not Transient.
public sealed class CursorRefusals : ICursorRefusals
{
    private static readonly string[] LimitWords = ["worker", "capacity", "concurrent", "quota", "limit"];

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

        if (LimitWords.Any(word => body.Contains(word, StringComparison.OrdinalIgnoreCase)))
        {
            return CursorRefusalKind.Capacity;
        }

        return status is 502 or 503 or 504 ? CursorRefusalKind.Transient : CursorRefusalKind.Other;
    }
}
