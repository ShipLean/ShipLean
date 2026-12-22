namespace ShipLean.Contracts.Agents.Cursor;

// Reads a Cursor refusal (status null when the call never got an answer) into a kind.
public interface ICursorRefusals
{
    CursorRefusalKind Classify(int? status, string body);
}
