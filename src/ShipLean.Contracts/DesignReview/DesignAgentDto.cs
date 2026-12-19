namespace ShipLean.Contracts.DesignReview;

// The Agent tab. NextBatch is every answer, comment and reply id not yet sent, from everyone; OlderOpen is the open comments sent in an earlier batch, offered unticked.
public sealed record DesignAgentDto(
    DesignSessionState State,
    string? Detail,
    IReadOnlyList<Guid> NextBatch,
    IReadOnlyList<Guid> OlderOpen,
    IReadOnlyList<DesignBatchDto> Batches);
