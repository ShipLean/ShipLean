using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.DemoAssets;

// What the two demo asset tools' tests share: a project of its own for each test (Joel is its admin, Priya a member, Tom not in it), the tools called over /mcp as an agent,
// and assets arranged straight in the database. It has no tests of its own.
public abstract class DemoAssetToolFixture : McpFixture
{
    protected override bool WithProbeTools => false;

    protected RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private protected async Task<ArrangedProject> ProjectAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private protected async Task<(Guid AssetId, Guid AttachmentId)> ArrangeAsync(ArrangedProject project, Action<DemoAssetBuilder> configure)
    {
        var builder = new DemoAssetBuilder(project.Id);
        configure(builder);
        await using var database = await OpenDatabaseAsync();
        return await builder.InsertAsync(database, Host.Services.GetRequiredService<IBlobStore>());
    }

    private protected async Task<McpReply> CallAsync(string tool, ArrangedProject? project, string arguments, TestUser? user = null)
    {
        var json = JsonNode.Parse(arguments)!.AsObject();
        if (project is not null)
        {
            json["project"] = project.Key;
        }

        return await CallToolAsync(await TokenAsync(user ?? TestUser.Joel, ReadWrite), tool, json.ToJsonString());
    }

    private protected async Task<JsonElement> OkAsync(string tool, ArrangedProject project, string arguments, TestUser? user = null)
    {
        var reply = await CallAsync(tool, project, arguments, user);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    // The project's live assets as the server holds them now.
    private protected async Task<IReadOnlyList<DemoAssetFile>> FilesAsync(ArrangedProject project)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDemoAssets>().FilesAsync(project.Id);
    }

    private protected async Task<int> AttachmentCountAsync(ArrangedProject project)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM attachment WHERE project_id = @id", new { id = project.Id });
    }

    protected static (string Code, string? Field, string Message) Error(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null, error.GetProperty("message").GetString()!);
    }
}
