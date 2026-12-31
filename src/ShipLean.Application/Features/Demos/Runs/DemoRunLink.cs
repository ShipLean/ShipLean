namespace ShipLean.Application.Features.Demos.Runs;

// Whose run gets the upload link of which hidden demo item, and the base URL every link is made from.
public sealed record DemoRunLink(Guid ProjectId, Guid ItemId, Guid UserId, Guid? AuthorizationId, string AgentStamp, string BaseUrl);
