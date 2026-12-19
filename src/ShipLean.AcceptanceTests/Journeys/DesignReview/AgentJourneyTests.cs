using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.AcceptanceTests.Lanes.DesignReview;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AgentReceiver;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.TestIds;
using ShipLean.AcceptanceTests.Harness;

namespace ShipLean.AcceptanceTests.Journeys.DesignReview;

// The agent half of design review, end to end through the real app: Joel presses Send to agent on SHIP-104's review page, a real loopback socket
// (TestAgentReceiver) stands in for agent-relay and gets the signed `created` / `prompted` webhooks, and the test then speaks for the relay the way
// it does: PUT the next version through the one-use upload link in the batch text, and post activities through the Linear-compatible GraphQL API
// with the connection's callback token. Each test arranges a design of its own (a name of its own) so the tests don't meet each other's batches.
[TestFixture]
public class AgentJourneyTests : DesignReviewSeededTest
{
    private const string CreateAgentActivity =
        "mutation createAgentActivity($input: AgentActivityCreateInput!) { agentActivity: agentActivityCreate(input: $input) { success } }";

    private const string Html = "<!doctype html><html><body><div id=\"opt-card\">Team workspace</div></body></html>";

    private static readonly Dictionary<string, string> Client = new() { ["X-ShipLean-Client"] = "design-review-agent-journey" };

    private readonly List<TestAgentReceiver> _receivers = [];

    // The acceptance host starts with no test user: registering ActingCurrentUser lets Host.ActAs write the attachment as Joel.
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<ActingCurrentUser>(sp => new ActingCurrentUser(sp, new CurrentUser(sp.GetRequiredService<ICurrentRequest>())));
        services.AddSingleton<ICurrentUser>(sp => sp.GetRequiredService<ActingCurrentUser>());
    };

    [TearDown]
    public async Task DisposeReceivers()
    {
        foreach (var receiver in _receivers)
        {
            await receiver.DisposeAsync();
        }

        _receivers.Clear();
    }

    [Test]
    public async Task Journey_SendGetANewVersionWithReplies()
    {
        // Arrange: a design with one comment, and an agent connection whose receiver is a socket of the test's.
        var review = await ArrangeAsync("Make the card taller.");

        // Act 1: Joel presses Send to agent on the Agent tab.
        await review.OpenAsync(Page);
        await SendAsync();

        // Assert 1: the receiver got a signed `created` for a design session, whose guidance holds the batch and an upload link.
        var created = (await DeliveredAsync(review.Receiver, 1))[0];
        created.IsSignedWith(review.SigningSecret).ShouldBeTrue();
        var body = JsonNode.Parse(created.Text)!;
        body["action"]!.GetValue<string>().ShouldBe("created");
        body["shipleanMode"]!.GetValue<string>().ShouldBe("design");
        var context = StartTextOf(body);
        context.ShouldBe(body["guidance"]![0]!["body"]!.GetValue<string>());
        context.ShouldContain("<design-batch");
        context.ShouldContain("Make the card taller.");
        var session = body["agentSession"]!["id"]!.GetValue<Guid>();

        // Act 2: as the relay does, the agent PUTs the next version through the link, then ends its turn with an elicitation holding the reply block.
        await UploadAsync(UploadTokenOf(context), Html + "<!-- v2 -->");
        await PostActivityAsync(review.CallbackToken, session, new { type = "elicitation", body = ReplyBlock((review.Comment, true, "Made the card taller.")) });

        // Assert 2: v2 swaps in, the agent waits again, and the comment is resolved by the agent in v2 with its reply.
        await Expect(Page.GetByTestId(DesignReviewTestIds.Version)).ToContainTextAsync("v2");
        await Expect(Page.GetByTestId(DesignReviewTestIds.AgentState)).ToHaveAttributeAsync("data-state", "waiting");
        await Page.GetByTestId(DesignReviewTestIds.TabComments).ClickAsync();
        var row = Page.GetByTestId(DesignReviewTestIds.PinRow);
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row).ToHaveAttributeAsync("data-state", "resolved");
        await Expect(row).ToContainTextAsync("Made the card taller.");
        await Expect(Page.GetByTestId(DesignReviewTestIds.ResolvedHeader)).ToHaveTextAsync("Resolved in v2");
    }

    [Test]
    public async Task Journey_TwoBatchesGoToOneSession()
    {
        // Arrange: a design with a comment; the first batch is sent and the agent answers it without a new version (changed: false).
        var review = await ArrangeAsync("First thing.");
        await review.OpenAsync(Page);
        await SendAsync();
        var first = JsonNode.Parse((await DeliveredAsync(review.Receiver, 1))[0].Text)!;
        var session = first["agentSession"]!["id"]!.GetValue<Guid>();
        var firstToken = UploadTokenOf(StartTextOf(first));
        await PostActivityAsync(review.CallbackToken, session, new { type = "elicitation", body = ReplyBlock((review.Comment, false, "Which card do you mean?")) });
        await Expect(Page.GetByTestId(DesignReviewTestIds.AgentState)).ToHaveAttributeAsync("data-state", "waiting");

        // Act: a second comment, and the second Send.
        await AddCommentAsync(review, "Second thing.");
        await SendAsync();

        // Assert: the receiver got a `prompted` for the same session with the new batch and a fresh upload link, and there is still one design session.
        var second = JsonNode.Parse((await DeliveredAsync(review.Receiver, 2))[1].Text)!;
        second["action"]!.GetValue<string>().ShouldBe("prompted");
        second["agentSession"]!["id"]!.GetValue<Guid>().ShouldBe(session);
        var prompt = second["agentActivity"]!["content"]!["body"]!.GetValue<string>();
        prompt.ShouldContain("Second thing.");
        UploadTokenOf(prompt).ShouldNotBe(firstToken);
        (await ScalarAsync<long>("SELECT count(*) FROM agent_session WHERE work_item_id = @item AND mode = 'design' AND design_name = @name", review.Name)).ShouldBe(1);

        // The newer batch revoked the first upload link: a PUT with it is refused.
        (await TryUploadAsync(firstToken, Html + "<!-- late -->")).IsSuccessStatusCode.ShouldBeFalse();

        // And Start agent still works on the Feature: it opens an implement session beside the design's, which the receiver gets as a plain `created`.
        var started = await Page.APIRequest.PostAsync($"/api/work-items/{SeedIds.DesignReview.Feature}/agent-session", new APIRequestContextOptions { Headers = Client });
        started.Ok.ShouldBeTrue(await started.TextAsync());
        var implement = JsonNode.Parse((await DeliveredAsync(review.Receiver, 3))[2].Text)!;
        implement["action"]!.GetValue<string>().ShouldBe("created");
        implement.AsObject().ContainsKey("shipleanMode").ShouldBeFalse();
        implement["agentSession"]!["id"]!.GetValue<Guid>().ShouldNotBe(session);
    }

    [Test]
    public async Task Journey_RefusedBatchShowsTheRelaysMessage()
    {
        // Arrange: a comment, the first Send, and the relay refusing it as agent-relay does for a sender it doesn't allow: an `error` activity
        // that is exactly the 3-line refusal block.
        const string message = "agent-relay only takes batches from people on its allow-list.";
        var review = await ArrangeAsync("Please move the card.");
        await review.OpenAsync(Page);
        await SendAsync();
        var session = JsonNode.Parse((await DeliveredAsync(review.Receiver, 1))[0].Text)!["agentSession"]!["id"]!.GetValue<Guid>();

        // Act
        await PostActivityAsync(review.CallbackToken, session, new { type = "error", body = RefusalBlock(message) });

        // Assert: the Agent tab shows the relay's sentence, and the comment is still in the next batch, unsent.
        var tab = Page.GetByTestId(DesignReviewTestIds.AgentState);
        await Expect(tab).ToHaveAttributeAsync("data-state", "refused");
        await Expect(tab.GetByTestId(DesignReviewTestIds.AgentDetail)).ToHaveTextAsync(message);
        await Expect(tab.GetByTestId(DesignReviewTestIds.AgentItem)).ToHaveCountAsync(1);
        await Expect(tab.GetByTestId(DesignReviewTestIds.AgentItem)).ToContainTextAsync("Please move the card.");

        // And Try again starts a new session (a refused `created` failed the first one).
        await Page.RunAndWaitForApiAsync($"/api/work-items/{SeedIds.DesignReview.Feature}/design/batches", "POST", () => tab.GetByTestId(DesignReviewTestIds.AgentSend).ClickAsync());
        var again = JsonNode.Parse((await DeliveredAsync(review.Receiver, 2))[1].Text)!;
        again["action"]!.GetValue<string>().ShouldBe("created");
        again["agentSession"]!["id"]!.GetValue<Guid>().ShouldNotBe(session);
    }

    private sealed record Arranged(TestAgentReceiver Receiver, string SigningSecret, string CallbackToken, string Name, Guid Attachment, Guid Comment)
    {
        public Task OpenAsync(IPage page) => page.GotoAsync($"/p/SHIP/design/mockups/SHIP-104?file={Uri.EscapeDataString(Name)}");
    }

    private async Task<Arranged> ArrangeAsync(string comment)
    {
        var receiver = new TestAgentReceiver();
        _receivers.Add(receiver);
        var connection = await ApiAsync("POST", "/api/instance/agent-connections", new { name = $"Relay {Guid.NewGuid():N}", receiverUrl = receiver.Url });
        await ExecuteAsync(
            "UPDATE project SET agent_connection_id = @connection, repo_url = 'https://github.com/ShipLean/ShipLean.git', repo_base_branch = 'main' WHERE id = @project",
            ("connection", connection.GetProperty("connection").GetProperty("id").GetGuid()), ("project", SeedIds.Projects.Ship));

        var name = $"agent-{Guid.NewGuid():N}.html";
        Host.ActAs(SeedIds.Users.Joel);
        using var scope = Host.Services.CreateScope();
        var added = await scope.ServiceProvider.GetRequiredService<IAttachmentStore>()
            .AddAsync(SeedIds.DesignReview.Feature, name, "text/html", new MemoryStream(Encoding.UTF8.GetBytes(Html)), design: true);
        var arranged = new Arranged(receiver, connection.GetProperty("signingSecret").GetString()!, connection.GetProperty("callbackToken").GetString()!, name, added.Id, Guid.Empty);
        return arranged with { Comment = await AddCommentAsync(arranged, comment) };
    }

    private async Task<Guid> AddCommentAsync(Arranged review, string body)
    {
        var anchor = new { selector = "#opt-card", name = (string?)null, textStart = (int?)null, textEnd = (int?)null, quote = "Team workspace", snippet = "<div id=\"opt-card\">Team workspace</div>" };
        var added = await ApiAsync("POST", $"/api/work-items/{SeedIds.DesignReview.Feature}/design/comments", new { designName = review.Name, attachmentId = review.Attachment, anchor, body });
        return added.GetProperty("id").GetGuid();
    }

    // The Agent tab's Send (or Try again), and the batch that comes back.
    private async Task SendAsync()
    {
        await Page.GetByTestId(DesignReviewTestIds.TabAgent).ClickAsync();
        await Page.RunAndWaitForApiAsync($"/api/work-items/{SeedIds.DesignReview.Feature}/design/batches", "POST", () => Page.GetByTestId(DesignReviewTestIds.AgentSend).ClickAsync());
    }

    // The Test host profile runs no delivery loop, so the test runs one pass of the app's own deliverer (as the loop does every few seconds) and then
    // reads what the receiver got. The receiver records a webhook before it answers, so the pass has returned by the time it shows.
    private async Task<IReadOnlyList<TestAgentReceiver.ReceivedWebhook>> DeliveredAsync(TestAgentReceiver receiver, int count)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AgentDeliverer>().RunDueAsync(CancellationToken.None);
        receiver.Received.Count.ShouldBe(count);
        return receiver.Received;
    }

    // What agent-relay hands Claude in design mode: promptContext's <guidance> element, which is XML-escaped (so ' arrives as &apos;).
    private static string StartTextOf(JsonNode body)
    {
        var match = Regex.Match(body["promptContext"]!.GetValue<string>(), "<guidance>(.*?)</guidance>", RegexOptions.Singleline);
        match.Success.ShouldBeTrue("promptContext has no <guidance> element");
        return System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static string UploadTokenOf(string text)
        => Uri.UnescapeDataString(Regex.Match(text, "uploads/design\\?token=([^'\\s\"<]+)").Groups[1].Value);

    // The agent's `curl -T`: no cookie, no client header, no Content-Type; the token is the credential.
    private async Task UploadAsync(string token, string html)
    {
        using var response = await TryUploadAsync(token, html);
        var text = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue(text);
    }

    private async Task<HttpResponseMessage> TryUploadAsync(string token, string html)
    {
        using var agent = new HttpClient { BaseAddress = new Uri(BaseUrl) };
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(html));
        return await agent.PutAsync($"/api/uploads/design?token={Uri.EscapeDataString(token)}", content);
    }

    private async Task PostActivityAsync(string callbackToken, Guid session, object content)
    {
        using var agent = new HttpClient { BaseAddress = new Uri(BaseUrl) };
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", callbackToken);
        using var response = await agent.PostAsJsonAsync("/linear/graphql", new { query = CreateAgentActivity, variables = new { input = new { agentSessionId = session, content } } });
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        response.IsSuccessStatusCode.ShouldBeTrue(body.ToJsonString());
        body["errors"].ShouldBeNull(body.ToJsonString());
    }

    private static string ReplyBlock(params (Guid Comment, bool Changed, string Reply)[] replies)
    {
        var json = new JsonObject { ["replies"] = new JsonArray(replies.Select(r => (JsonNode)new JsonObject { ["comment"] = r.Comment.ToString(), ["changed"] = r.Changed, ["reply"] = r.Reply }).ToArray()) };
        return $"I made the changes.\n\n```shiplean-design-reply\n{json.ToJsonString()}\n```";
    }

    // agent-relay's refusal: exactly three lines, the opening fence and tag, one JSON line, the closing fence.
    private static string RefusalBlock(string message)
        => $"```shiplean-design-refusal\n{new JsonObject { ["reason"] = "notAllowed", ["message"] = message }.ToJsonString()}\n```";

    private async Task<JsonElement> ApiAsync(string method, string path, object? body = null)
    {
        var response = await Page.Context.APIRequest.FetchAsync(path, new APIRequestContextOptions { Method = method, Headers = Client, DataObject = body });
        var text = await response.TextAsync();
        response.Ok.ShouldBeTrue(text);
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync();
    }

    private async Task<T> ScalarAsync<T>(string sql, string name)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("item", SeedIds.DesignReview.Feature);
        command.Parameters.AddWithValue("name", name);
        return (T)(await command.ExecuteScalarAsync())!;
    }
}
