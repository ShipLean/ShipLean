using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.DesignReview;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.DesignReview.Agent;

// Batches on designs of SHIP-104 that each test makes for itself (a name of its own), with IDesignSessions replaced by a recording double.
public abstract class DesignBatchFixture : ApiFixture
{
    private Guid _connectionId;

    protected RecordingDesignSessions Sessions { get; } = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddSingleton<IDesignSessions>(Sessions);
        services.AddSingleton<IBlobStore, InMemoryBlobStore>();
        services.AddScoped<IDesignCommentReads, BatchIdCommentReads>();
    };

    [OneTimeSetUp]
    public async Task ArrangeConnectionAsync()
    {
        _connectionId = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO agent_connection (id, type, name, receiver_url, signing_secret_protected, signing_secret_last4, callback_token_hash, callback_token_last4, created_at, updated_at)
            VALUES (@id, 'linear-compatible', 'Batch test', 'https://relay.example.com/hook', 'x', 'xxxx', @hash, 'xxxx', now(), now())
            """,
            new { id = _connectionId, hash = _connectionId.ToByteArray() });
    }

    [SetUp]
    public void ResetSessions()
    {
        Sessions.Reset();
    }

    protected static string BatchesUrl => $"api/work-items/{SeedIds.DesignReview.Feature}/design/batches";

    protected static string EndUrl => $"api/work-items/{SeedIds.DesignReview.Feature}/design/session/end";

    protected static string ReviewUrl(string name) => $"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={Uri.EscapeDataString(name)}";

    protected async Task<(string Name, Guid AttachmentId)> ArrangeDesignAsync()
    {
        var name = $"design-{Guid.NewGuid():N}.html";
        var id = Guid.NewGuid();
        // The page read opens the design's file (B2's answers), so it needs a blob behind the row.
        await Host.Services.GetRequiredService<IBlobStore>().PutAsync("attachments/none", new MemoryStream("<html></html>"u8.ToArray()), "text/html", CancellationToken.None);
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, design)
            VALUES (@id, @item, @name, 'text/html', 1, 'attachments/none', @user, now(), true)
            """,
            new { id, item = SeedIds.DesignReview.Feature, name, user = SeedIds.Users.Joel });
        return (name, id);
    }

    // A session row that Sessions will answer for the next Send.
    protected async Task<Guid> QueueSessionAsync(string designName)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO agent_session (id, work_item_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at, mode, design_name)
            VALUES (@id, @item, @connection, 'inputRequired', 'https://example.com/r.git', 'main', now(), @user, now(), 'design', @designName)
            """,
            new { id, item = SeedIds.DesignReview.Feature, connection = _connectionId, user = SeedIds.Users.Joel, designName });
        Sessions.QueueSession(id);
        return id;
    }

    protected async Task<Guid> AddAnswerAsync(string name, Guid attachmentId, string label)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO design_answer (id, work_item_id, design_name, attachment_id, question, value, label, recorded_as, author_id, created_at)
            VALUES (@id, @item, @name, @attachmentId, 'D4', 'recommended', @label, 'decision', @user, now())
            """,
            new { id, item = SeedIds.DesignReview.Feature, name, attachmentId, label, user = SeedIds.Users.Joel });
        return id;
    }

    protected async Task<Guid> AddCommentAsync(string name, Guid attachmentId, string body, string quote = "Team workspace")
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, author_id, body, selector, quote, snippet, created_at)
            VALUES (@id, @item, @name, @attachmentId, @user, @body, '#opt-card', @quote, '<div id="opt-card"></div>', now())
            """,
            new { id, item = SeedIds.DesignReview.Feature, name, attachmentId, body, quote, user = SeedIds.Users.Joel });
        return id;
    }

    protected async Task<Guid> AddReplyAsync(string name, Guid attachmentId, Guid parent, string body)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, parent_id, author_id, body, created_at)
            VALUES (@id, @item, @name, @attachmentId, @parent, @user, @body, now())
            """,
            new { id, item = SeedIds.DesignReview.Feature, name, attachmentId, parent, body, user = SeedIds.Users.Joel });
        return id;
    }

    // A batch row made directly, with the items stamped on it, for the tests that start from a stored state.
    protected async Task<Guid> InsertBatchAsync(string name, Guid attachmentId, string state, Guid? sessionId, TimeSpan age, params Guid[] commentsAndAnswers)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO design_batch (id, work_item_id, design_name, attachment_id, sent_by, created_at, state, agent_session_id)
            VALUES (@id, @item, @name, @attachmentId, @user, now() - @age, @state, @sessionId)
            """,
            new { id, item = SeedIds.DesignReview.Feature, name, attachmentId, user = SeedIds.Users.Joel, age, state, sessionId });
        await connection.ExecuteAsync(
            "UPDATE design_comment SET batch_id = @id WHERE id = ANY(@ids); UPDATE design_answer SET batch_id = @id WHERE id = ANY(@ids)", new { id, ids = commentsAndAnswers });
        return id;
    }

    // Connects the project to the test's agent connection, or removes it; archived keeps it but archives the connection.
    protected async Task SetConnectionAsync(bool connected, bool archived = false)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "UPDATE project SET agent_connection_id = CASE WHEN @connected THEN (SELECT id FROM agent_connection WHERE name = 'Batch test') END WHERE id = @project",
            new { project = SeedIds.Projects.Ship, connected });
        await connection.ExecuteAsync("UPDATE agent_connection SET archived_at = CASE WHEN @archived THEN now() END WHERE name = 'Batch test'", new { archived });
    }

    // Ends the design's session row so the next QueueSessionAsync may start another (one live row per design).
    protected Task EndSessionRowAsync(Guid sessionId)
        => ScalarAsync<int>("WITH s AS (UPDATE agent_session SET state = 'stale', ended_at = now() WHERE id = @sessionId RETURNING 1) SELECT count(*)::int FROM s", new { sessionId });

    protected async Task<T> ScalarAsync<T>(string sql, object parameters)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.ExecuteScalarAsync<T>(sql, parameters) ?? throw new InvalidOperationException("No row.");
    }

    // The batch the agent returned: it stops being open.
    protected async Task ReturnBatchAsync(Guid batchId)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE design_batch SET state = 'returned', finished_at = now() WHERE id = @batchId", new { batchId });
    }

    protected static string UploadTokenOf(string text)
        => Uri.UnescapeDataString(System.Text.RegularExpressions.Regex.Match(text, "uploads/design\\?token=([^'\\s]+)").Groups[1].Value);
}
