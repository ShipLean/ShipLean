namespace ShipLean.TestSupport.Rituals;

// One call a ritual fake recorded: the method and its arguments, in order.
public sealed record RitualFakeCall(string Method, IReadOnlyList<object?> Arguments);
