using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.TestSupport.Cursor;

// What FakeCursorApi.ScriptStream stores: the events, then a failure or an open stream.
internal sealed record ScriptedStream(IReadOnlyList<CursorRunEvent> Events, Exception? ThenFail, bool ThenStayOpen);
