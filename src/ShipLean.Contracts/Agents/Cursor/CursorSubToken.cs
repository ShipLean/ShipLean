using System.Text;

namespace ShipLean.Contracts.Agents.Cursor;

// The one-hour token POST /v1/sub-tokens mints for one person. The token never shows in ToString, so a logged value cannot leak it.
public sealed record CursorSubToken(string Token, DateTimeOffset ExpiresAt)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("ExpiresAt = ").Append(ExpiresAt);
        return true;
    }
}
