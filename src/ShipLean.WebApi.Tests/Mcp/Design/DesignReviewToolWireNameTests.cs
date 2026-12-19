using ShipLean.LocalEnvironment.Blobs;
using ShipLean.Contracts.Blobs;
using ShipLean.Application.Fakes.Blobs;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Design;

// design_review's key names, on a database of its own: the test adds comments, so it can't share one with the list test.
[TestFixture]
public partial class DesignReviewToolWireNameTests : McpFixture
{
    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices?.Invoke(services);
        services.AddSingleton<IBlobStore, InMemoryBlobStore>();
    };

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    // McpResultWireNameTests can't see inside the JsonElements the tool returns, so this walks them: the fullest page (a reply, a
    // resolved comment and an answer) must have snake_case keys at every depth.
    [Test]
    public async Task DesignReviewTool_WhenTheDesignHasRepliesResolvedCommentsAndAnswers_ShouldWriteSnakeCaseKeysAtEveryDepth()
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, parent_id, author_id, by_agent, body, created_at)
                VALUES (gen_random_uuid(), @feature, 'review.html', @page, @comment, @joel, false, 'A reply.', now());
                INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, author_id, by_agent, body, selector, anchor_name, quote, snippet, created_at,
                                            resolved_at, resolved_by, resolved_by_agent, resolved_in_attachment_id)
                VALUES (gen_random_uuid(), @feature, 'review.html', @page, @joel, false, 'A resolved one.', 'main > h1', 'Heading', 'Team', '<h1>Team</h1>', now(),
                        now(), @joel, false, @page);
                INSERT INTO design_answer (id, work_item_id, design_name, attachment_id, question, value, label, recorded_as, author_id, created_at)
                VALUES (gen_random_uuid(), @feature, 'review.html', @page, 'D4', 'a', 'Option A', 'decision', @joel, now())
                """,
                new { feature = SeedIds.DesignReview.Feature, page = SeedIds.DesignReview.Page, comment = SeedIds.DesignReview.Comment, joel = SeedIds.Users.Joel });
        }

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "design_review", """{"feature":"SHIP-104","name":"review.html"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        var comments = result.GetProperty("comments").EnumerateArray().ToList();
        comments.ShouldContain(c => c.GetProperty("replies").GetArrayLength() > 0);
        comments.Any(c => c.TryGetProperty("resolved", out var resolved) && resolved.ValueKind == JsonValueKind.Object).ShouldBeTrue();
        result.GetProperty("answers").GetArrayLength().ShouldBeGreaterThan(0);
        var notSnake = new List<string>();
        WalkKeys(result, "$", notSnake);
        notSnake.ShouldBeEmpty();
    }

    private static void WalkKeys(JsonElement element, string path, List<string> notSnake)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (!SnakeCase().IsMatch(property.Name))
                    {
                        notSnake.Add($"{path}.{property.Name}");
                    }

                    WalkKeys(property.Value, $"{path}.{property.Name}", notSnake);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    WalkKeys(item, $"{path}[{index++}]", notSnake);
                }

                break;
        }
    }

    [GeneratedRegex("^[a-z0-9]+(_[a-z0-9]+)*$")]
    private static partial Regex SnakeCase();
}
