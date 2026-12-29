namespace ShipLean.WebApi.Features.Mcp;

// What agents are told where a token project has nothing to report (SHIP-177 contract C8).
internal static class TokenWords
{
    public const string NoCapacity = "This project estimates in tokens, so sprints have no capacity or velocity.";
}
