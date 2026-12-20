namespace ShipLean.Contracts.Agents.Cursor;

// Every non-2xx answer from Cursor. Body is Cursor's own text, kept for the session's end detail after AgentErrorText.Scrub. Kind comes
// from ICursorRefusals.Classify; the message leaves the body out.
public sealed class CursorApiException(int? status, string body, CursorRefusalKind kind)
    : Exception(status is null ? "Cursor could not be reached." : $"Cursor answered {status}.")
{
    public int? Status { get; } = status;

    public string Body { get; } = body;

    public CursorRefusalKind Kind { get; } = kind;
}
