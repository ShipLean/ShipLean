using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

public sealed class CursorRefusals : ICursorRefusals
{
    // TODO: Capacity and Other come from Cursor's real refusal answers once the capacity server task reads them; until then 401 and 403 are
    // Auth, 409 is Duplicate and everything else is Transient.
    public CursorRefusalKind Classify(int? status, string body) => status switch
    {
        401 or 403 => CursorRefusalKind.Auth,
        409 => CursorRefusalKind.Duplicate,
        _ => CursorRefusalKind.Transient,
    };
}
