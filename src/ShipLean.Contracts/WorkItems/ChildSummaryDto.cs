using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Contracts.WorkItems;

public sealed record ChildSummaryDto(Guid Id, string Key, TypeRef Type, string Title, StateRef State, UserRef? Assignee, decimal? Points, SprintRef? Sprint,
    TokenEstimateDto? Tokens = null);
