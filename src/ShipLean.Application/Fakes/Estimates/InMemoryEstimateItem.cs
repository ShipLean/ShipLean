using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Fakes.Estimates;

// What InMemoryTokenEstimates needs to know of one work item.
public sealed record InMemoryEstimateItem(Guid ProjectId, Guid Id, Guid? ParentId, WorkItemTypeId Type, StateCategory State, long? EstimateTokens);
