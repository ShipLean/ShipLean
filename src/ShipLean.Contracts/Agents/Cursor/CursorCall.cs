using System.Text;

namespace ShipLean.Contracts.Agents.Cursor;

// Where and as whom one Cursor call goes: the API origin (https://api.cursor.com or the connection's own) and the bearer, which is the
// connection's key or a sub-token. The bearer never shows in ToString, so a logged call cannot leak it.
public sealed record CursorCall(string ApiOrigin, string BearerToken)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("ApiOrigin = ").Append(ApiOrigin);
        return true;
    }
}
