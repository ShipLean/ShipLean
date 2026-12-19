namespace ShipLean.Contracts.DesignReview;

// An answer confirmed in the panel. Question is the ask's ref ("D4"), null when it names none. Sent is true once a batch carried it to the agent.
public sealed record DesignAnswerDto(Guid Id, string? Question, string Value, string Label, DesignAnswerRecord RecordedAs, string Author, string CreatedLabel, bool Sent);
