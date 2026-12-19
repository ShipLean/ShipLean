namespace ShipLean.Application.Features.DesignReview.Agent;

public sealed record DesignBatchAnswer(Guid Id, string? Question, string Value, string Label, string Author);
