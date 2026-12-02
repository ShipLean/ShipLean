namespace ShipLean.Application.Features.Demos.Reads;

// One row of SprintDemoLatestSession: EndedAt is when the session ended, or its last activity.
internal sealed record SprintDemoSessionRow(string State, bool Live, DateTimeOffset EndedAt, string? EndReason, string? EndDetail, string? Message);
