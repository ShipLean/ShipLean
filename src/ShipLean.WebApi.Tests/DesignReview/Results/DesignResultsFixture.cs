using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Events;
using ShipLean.Contracts.Events;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.DesignReview.Agent;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// A design with a batch working on a session of its own, as the agent's side meets it: its upload link from the batch text, the comments it was sent, and the session's activities
// reported through IAgentReports as the relay reports them. The file limit is small so a too-large upload is cheap to send.
public abstract class DesignResultsFixture : DesignBatchFixture
{
    protected const long FileLimit = 4096;

    protected const string Html = "<!doctype html><html><body><h1>Next version</h1></body></html>";

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton(new AttachmentLimits(FileLimit));
        services.AddSingleton(StageHook);
        services.RemoveAll<IProjectEvents>();
        services.AddSingleton<IProjectEvents>(provider => Events = new TeeProjectEvents(ActivatorUtilities.CreateInstance<InMemoryProjectEvents>(provider)));
        services.AddScoped<IAttachmentStore>(sp => new HookedAttachmentStore(sp.GetRequiredService<AttachmentStore>(), sp.GetRequiredService<StageHook>()));
    };

    // The host's bus with each publish noted at once.
    private TeeProjectEvents Events { get; set; } = null!;

    protected IReadOnlyList<DesignReviewChanged> DesignEvents(string name) => Events.Published.OfType<DesignReviewChanged>().Where(e => e.DesignName == name).ToList();

    protected StageHook StageHook { get; } = new();

    [SetUp]
    public void ResetStageHook() => StageHook.BeforeStage = null;

    protected sealed record Working(string Name, Guid Attachment, Guid Session, DesignBatchDto Batch, IReadOnlyList<Guid> Comments, string Token);

    // Sends a batch of fresh comments on a fresh design and returns what the agent was given.
    protected async Task<Working> StartWorkingAsync(int comments = 2)
    {
        await SetConnectionAsync(true);
        var (name, attachment) = await ArrangeDesignAsync();
        var session = await QueueSessionAsync(name);
        var ids = new List<Guid>();
        for (var i = 0; i < comments; i++)
        {
            ids.Add(await AddCommentAsync(name, attachment, $"Comment {i}"));
        }

        var batch = await SendAsync(name, ids);
        return new Working(name, attachment, session, batch, ids, UploadTokenOf(Sessions.Sent[^1].PromptText));
    }

    protected async Task<DesignBatchDto> SendAsync(string name, IEnumerable<Guid> items)
    {
        using var response = await Api.PostJsonAsync(BatchesUrl, new DesignBatchRequest(name, items.ToList(), null));
        return await response.ReadAsync<DesignBatchDto>();
    }

    protected Task<HttpResponseMessage> UploadAsync(string token, byte[]? body = null)
        => Client.PutAsync($"api/uploads/design?token={Uri.EscapeDataString(token)}", new ByteArrayContent(body ?? System.Text.Encoding.UTF8.GetBytes(Html)));

    protected async Task ReportAsync(Guid session, string type, string body)
    {
        var connectionId = await ScalarAsync<Guid>("SELECT id FROM agent_connection WHERE name = 'Batch test'", new { });
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(connectionId, "Batch test"), new AgentActivityCreate(session, type, body, null, null, null, false, null, null));
    }

    protected static string ReplyBlock(params (Guid Comment, bool Changed, string Reply)[] replies)
        => "I made the changes.\n\n```shiplean-design-reply\n"
            + $"{{\"replies\":[{string.Join(",", replies.Select(r => $"{{\"comment\":\"{r.Comment}\",\"changed\":{(r.Changed ? "true" : "false")},\"reply\":\"{r.Reply}\"}}"))}]}}\n```";

    protected async Task<BatchRow> BatchRowAsync(Guid batchId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<BatchRow>(
            "SELECT state, detail, returned_attachment_id AS returnedAttachmentId FROM design_batch WHERE id = @batchId", new { batchId });
    }

    protected async Task<IReadOnlyList<ReplyRow>> RepliesAsync(Guid commentId)
    {
        await using var connection = await OpenDatabaseAsync();
        return (await connection.QueryAsync<ReplyRow>(
            "SELECT body, by_agent AS byAgent, author_id AS authorId, batch_id AS batchId, attachment_id AS attachmentId FROM design_comment WHERE parent_id = @commentId ORDER BY created_at, id", new { commentId })).ToList();
    }

    protected async Task<CommentRow> CommentRowAsync(Guid commentId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<CommentRow>(
            "SELECT batch_id AS batchId, resolved_at IS NOT NULL AS resolved, resolved_by_agent AS resolvedByAgent, resolved_by AS resolvedBy, resolved_in_attachment_id AS resolvedIn FROM design_comment WHERE id = @commentId", new { commentId });
    }

    protected Task<string> SessionStateAsync(Guid session) => ScalarAsync<string>("SELECT state FROM agent_session WHERE id = @session", new { session });

    protected static void ShouldBeHtmlOk(HttpResponseMessage response) => response.StatusCode.ShouldBe(HttpStatusCode.OK);

    protected sealed record BatchRow(string State, string? Detail, Guid? ReturnedAttachmentId);

    protected sealed record ReplyRow(string Body, bool ByAgent, Guid? AuthorId, Guid? BatchId, Guid AttachmentId);

    protected sealed record CommentRow(Guid? BatchId, bool Resolved, bool ResolvedByAgent, Guid? ResolvedBy, Guid? ResolvedIn);
}
