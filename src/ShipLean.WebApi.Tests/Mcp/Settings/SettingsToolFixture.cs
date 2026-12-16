using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Settings;

// The settings tools over /mcp, each test on a project of its own: Joel is its admin and Priya a member who is not.
public abstract class SettingsToolFixture : McpFixture
{
    protected static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    protected override bool WithProbeTools => false;

    protected RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private protected async Task<ArrangedProject> ProjectAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private protected async Task<McpReply> CallAsync(string tool, ArrangedProject project, string arguments, TestUser? user = null, string? plan = null)
    {
        var json = JsonNode.Parse(arguments)!.AsObject();
        json["project"] = project.Key;
        if (plan is not null)
        {
            json["plan"] = plan;
        }

        return await CallToolAsync(await TokenAsync(user ?? TestUser.Joel, ReadWritePlan), tool, json.ToJsonString());
    }

    private protected async Task<JsonElement> OkAsync(string tool, ArrangedProject project, string arguments, TestUser? user = null, string? plan = null)
    {
        var reply = await CallAsync(tool, project, arguments, user, plan);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    // The preview's plan, after checking it is a preview.
    private protected async Task<string> PlanAsync(string tool, ArrangedProject project, string arguments)
    {
        var preview = await OkAsync(tool, project, arguments);
        preview.GetProperty("applied").GetBoolean().ShouldBeFalse();
        preview.GetProperty("expires_in_minutes").GetInt32().ShouldBe(15);
        return preview.GetProperty("plan").GetString().ShouldNotBeNull();
    }

    private protected async Task<JsonElement> SettingsAsync(ArrangedProject project, string section, TestUser? user = null)
        => (await OkAsync("project_settings", project, $$"""{"section":"{{section}}"}""", user)).GetProperty(section);

    protected static (string Code, string? Field, string Message) Error(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null, error.GetProperty("message").GetString()!);
    }
}
