namespace ShipLean.Contracts.Agents.Cursor;

// Every non-2xx answer from Cursor. Body is Cursor's own text, kept for the session's end detail after AgentErrorText.Scrub. Kind comes
// from ICursorRefusals.Classify; the message leaves the body out, and is plain text when the caller
// passes one (an answer that could not be read, a stream that kept closing).
public sealed class CursorApiException(int? status, string body, CursorRefusalKind kind, string? message = null)
    : Exception(message ?? (status is null ? "Cursor could not be reached." : $"Cursor answered {status}."))
{
    public int? Status { get; } = status;

    public string Body { get; } = body;

    public CursorRefusalKind Kind { get; } = kind;
}
