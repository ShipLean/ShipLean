using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.TestSupport.Cursor;

// One call the fake saw: the method name (nameof(ICursorAgentsApi.X)), the CursorCall and the other arguments in order.
public sealed record CursorApiCall(string Method, CursorCall Call, IReadOnlyList<object> Arguments);
