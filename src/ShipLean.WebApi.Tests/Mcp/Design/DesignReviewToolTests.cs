using ShipLean.LocalEnvironment.Blobs;
using ShipLean.Contracts.Blobs;
using ShipLean.Application.Fakes.Blobs;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Design;

// design_review as Joel on SHIP-104's seeded design (SHIP has design review on).
[TestFixture]
public class DesignReviewToolTests : McpFixture
{
    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices?.Invoke(services);
        services.AddSingleton<IBlobStore, InMemoryBlobStore>();
    };

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    [Test]
    public async Task DesignReviewTool_ShouldListOpenComments()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "design_review", """{"feature":"ship-104","name":"review.html"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        var comment = result.GetProperty("comments").EnumerateArray().ShouldHaveSingleItem();
        comment.GetProperty("id").GetGuid().ShouldBe(SeedIds.DesignReview.Comment);
        comment.GetProperty("anchor").GetProperty("selector").GetString().ShouldNotBeNull().ShouldContain("opt-card");
        (!comment.TryGetProperty("resolved", out var resolved) || resolved.ValueKind == JsonValueKind.Null).ShouldBeTrue();
        result.GetProperty("asks")[0].GetProperty("kind").GetString().ShouldBe("decision");
        comment.GetProperty("attachment_id").GetGuid().ShouldBe(SeedIds.DesignReview.Page);
        comment.GetProperty("created_label").GetString().ShouldNotBeNullOrEmpty();
        comment.TryGetProperty("attachmentId", out _).ShouldBeFalse();
        result.TryGetProperty("agent", out _).ShouldBeFalse();
    }

    [Test]
    public async Task DesignReviewTool_WhenTheNameIsNotADesign_ShouldBeNotADesign()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "design_review", """{"feature":"SHIP-104","name":"dashboard.html"}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.NotADesign);
    }
}
