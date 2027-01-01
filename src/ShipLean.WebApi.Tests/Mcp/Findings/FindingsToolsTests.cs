using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Findings;

// Who findings_guide and findings_report answer.
[TestFixture]
public class FindingsToolsTests : McpFixture
{
    private static readonly string[] Tools = ["findings_guide", "findings_report"];

    protected override bool WithProbeTools => false;

    private async Task SetFindingsAsync(Guid projectId, string appName, bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectFindings.SetEnabledAsync(connection, projectId, appName, enabled);
    }

    private async Task<List<string?>> ErrorCodesAsync(string projectKey)
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);
        var codes = new List<string?>();
        foreach (var tool in Tools)
        {
            var reply = await CallToolAsync(token, tool, $$"""{"project":"{{projectKey}}"}""");
            codes.Add(reply.IsToolError() ? reply.Structured().GetProperty("error").GetProperty("code").GetString() : null);
        }

        return codes;
    }

    [Test]
    public async Task FindingsTools_WhenFindingsIsOff_ShouldAnswerFindingsDisabled()
    {
        await SetFindingsAsync(SeedIds.Projects.Ship, "Ship App", enabled: true);
        (await ErrorCodesAsync("SHIP")).ShouldBe([null, null]);
        await SetFindingsAsync(SeedIds.Projects.Ship, "Ship App", enabled: false);

        var codes = await ErrorCodesAsync("SHIP");

        codes.ShouldBe([ApiErrorCodes.FindingsDisabled, ApiErrorCodes.FindingsDisabled]);
    }

    // Findings is on for PART, so only membership can refuse.
    [Test]
    public async Task FindingsTools_WhenTheProjectIsNotTheirs_ShouldAnswerNotFound()
    {
        await SetFindingsAsync(SeedIds.Projects.Part, "Part App", enabled: true);

        var codes = await ErrorCodesAsync("PART");

        codes.ShouldBe([ApiErrorCodes.NotFound, ApiErrorCodes.NotFound]);
    }
}
