namespace ShipLean.Contracts.DesignReview;

// One batch sent to the design's agent. Version is the design version it was sent on; ReturnedVersion is the version the agent uploaded, once it has. Answers and Comments count what it carried.
public sealed record DesignBatchDto(Guid Id, int Version, string SentBy, string SentLabel, DesignBatchState State, string? Detail, int? ReturnedVersion, int Answers, int Comments);
