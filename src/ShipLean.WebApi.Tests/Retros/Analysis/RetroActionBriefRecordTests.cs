using System.Data.Common;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Features.Asks.Questions;
using ShipLean.Application.Features.WorkItemDetails.Comments;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Retros;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Retros.Analysis;

// The standard format of an action item (C1, C3, C8) through record_retro_analysis: what is refused, what the preview shows and what the apply writes.
// Each scenario arranges its own sprint, so the points of one never reach another.
[TestFixture]
public class RetroActionBriefRecordTests : McpFixture
{
    private readonly FailingWrites _failing = new();

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.Replace(ServiceDescriptor.Scoped<IQuestionWrites>(sp => new SwitchableQuestionWrites(ActivatorUtilities.CreateInstance<QuestionWrites>(sp), _failing)));
        services.Replace(ServiceDescriptor.Scoped<ICommentStore>(sp => new SwitchableCommentStore(ActivatorUtilities.CreateInstance<CommentStore>(sp), _failing)));
    };

    [SetUp]
    public void StopFailing()
    {
        _failing.Questions = false;
        _failing.Comments = false;
    }

    [Test]
    public async Task Preview_WhenActingFixHasNoBrief_ShouldNameProblem()
    {
        var world = await WorldAsync();
        var points = await world.PointsAsync(2);

        var reply = await world.PreviewRawAsync(points, [Pat("a", points)], [Fx("a", "Guide line", "guide"), Fx("a", "Analyser", "analyzer")]);

        ErrorField(reply).ShouldBe(("validation", "fixes[1].problem"));
    }

    [TestCase("blank problem", "problem")]
    [TestCase("one example", "examples")]
    [TestCase("null example", "examples")]
    [TestCase("blank example", "examples")]
    [TestCase("one option", "options")]
    [TestCase("seven options", "options")]
    [TestCase("null option", "options")]
    [TestCase("blank name", "options")]
    [TestCase("long name", "options")]
    [TestCase("blank description", "options")]
    [TestCase("none recommended", "options")]
    [TestCase("two recommended", "options")]
    [TestCase("same name twice", "options")]
    [TestCase("same name once on one line", "options")]
    [TestCase("null question", "questions")]
    [TestCase("blank question", "questions")]
    [TestCase("null criterion", "acceptance_criteria")]
    [TestCase("blank criterion", "acceptance_criteria")]
    [TestCase("no criteria", "acceptance_criteria")]
    public async Task Preview_WhenBriefIsIncomplete_ShouldNameTheField(string broken, string field)
    {
        var world = await WorldAsync();
        var points = await world.PointsAsync(2);
        var fix = Briefed("a", "Analyser", points);
        Break(fix, broken);

        var reply = await world.PreviewRawAsync(points, [Pat("a", points)], [fix]);

        ErrorField(reply).ShouldBe(("validation", $"fixes[0].{field}"));
    }

    [Test]
    public async Task Preview_WhenOtherFixSendsSomeFields_ShouldCheckThemToo()
    {
        var world = await WorldAsync();
        var points = await world.PointsAsync(2);
        var partial = Fx("a", "Guide line", "guide");
        partial["problem"] = "Checks run late.";

        var reply = await world.PreviewRawAsync(points, [Pat("a", points)], [Briefed("a", "Analyser", points), partial]);

        ErrorField(reply).ShouldBe(("validation", "fixes[1].examples"));
    }

    [Test]
    public async Task Preview_WhenExampleNamesAPointOfAnotherPattern_ShouldNameIt()
    {
        var world = await WorldAsync();
        var points = await world.PointsAsync(3);
        var fix = Briefed("a", "Analyser", [points[0], points[2]]);

        var reply = await world.PreviewRawAsync(points, [Pat("a", points[..2]), Pat("b", points[2..])], [fix]);

        ErrorField(reply).ShouldBe(("validation", "fixes[0].examples"));
        reply.Structured().GetProperty("error").GetProperty("message").GetString()!.ShouldContain(points[2].ToString());
    }

    [Test]
    public async Task Preview_WhenFixIsDiscardedOrNotTheTopOne_ShouldNeedNoBrief()
    {
        var world = await WorldAsync();
        var points = await world.PointsAsync(2);

        var result = await world.PreviewAsync(
            points, [Pat("a", points[..1]), Pat("b", points[1..])],
            [Fx("a", "Guide line", "guide"), Briefed("a", "Analyser", [points[0], points[0]]), Fx("b", "Not a fix", "analyzer", "discarded")]);

        result.GetProperty("would_create").EnumerateArray().Select(line => line.GetProperty("title").GetString()).ShouldBe(["Analyser"]);
    }

    [Test]
    public async Task Preview_ShouldShowTheTextTheApplyWrites()
    {
        var world = await WorldAsync();
        var points = new[] { await world.ItemPointAsync(), await world.PointAsync() };
        var fixes = new[] { Briefed("a", "Analyser", points) };

        var preview = await world.PreviewAsync(points, [Pat("a", points)], fixes);
        var applied = await world.ApplyPlanAsync(preview.GetProperty("plan").GetString()!, points, [Pat("a", points)], fixes);

        var line = preview.GetProperty("would_create")[0];
        line.GetProperty("description").GetString().ShouldBe(world.ExpectedSections());
        line.GetProperty("acceptance_criteria").EnumerateArray().Select(c => c.GetString()).ShouldBe(["A late check is not possible"]);
        line.GetProperty("question").GetProperty("text").GetString().ShouldBe("Which option should this action item take? Recommended: Run it first.");
        line.GetProperty("question").GetProperty("options").EnumerateArray().Select(o => o.GetString()).ShouldBe(["Run it first", "Delete it"]);
        // Not the whole line: its possible duplicates are whatever else is open by then.
        foreach (var name in new[] { "description", "acceptance_criteria", "question" })
        {
            applied.GetProperty("would_create")[0].GetProperty(name).GetRawText().ShouldBe(line.GetProperty(name).GetRawText());
        }

    }

    [Test]
    public async Task Apply_WhenCreating_ShouldWriteTheFormatAndAskThePickOneQuestion()
    {
        var world = await WorldAsync();
        var points = new[] { await world.ItemPointAsync(), await world.PointAsync() };

        var applied = await world.ApplyAsync(points, [Pat("a", points)], [Briefed("a", "Analyser", points)]);

        applied.GetProperty("warnings").GetArrayLength().ShouldBe(0);
        var key = applied.GetProperty("created")[0].GetString()!;
        await using var connection = await OpenDatabaseAsync();
        var item = await connection.QuerySingleAsync<(Guid Id, string Description, string Criteria)>(
            "SELECT id, description, acceptance_criteria::text FROM work_item WHERE key = @key", new { key });
        item.Description.ShouldBe(world.ExpectedSections());
        item.Criteria.ShouldContain("A late check is not possible");
        var read = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "get_work_item", $$"""{"key":"{{key}}"}""");
        var question = read.Structured().GetProperty("questions").EnumerateArray().ShouldHaveSingleItem();
        question.GetProperty("text").GetString().ShouldBe("Which option should this action item take? Recommended: Run it first.");
        question.GetProperty("options").EnumerateArray().Select(o => o.GetString()).ShouldBe(["Run it first", "Delete it"]);
        (await CommentsAsync(connection, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Apply_WhenExisting_ShouldCommentAndLeaveTheDescriptionAlone()
    {
        var world = await WorldAsync();
        var points = new[] { await world.ItemPointAsync(), await world.PointAsync() };
        var existing = await world.ExistingActionAsync(await world.PointAsync());

        var applied = await world.ApplyAsync(points, [Pat("a", points)], [Briefed("a", "Analyser", points, existing.Key)]);

        await using var connection = await OpenDatabaseAsync();
        var comment = (await CommentsAsync(connection, existing.Id)).ShouldHaveSingleItem();
        comment.ShouldBe(applied.GetProperty("would_add")[0].GetProperty("comment").GetString());
        comment.ShouldBe($"More evidence from a retro analysis for: Analyser\n\n{world.ExpectedSections()}\n\n## Acceptance criteria\n\n- A late check is not possible");
        (await connection.QuerySingleAsync<string>("SELECT description FROM work_item WHERE id = @Id", new { existing.Id })).ShouldBeEmpty();
        (await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM question WHERE work_item_id = @Id", new { existing.Id })).ShouldBe(0);
    }

    [Test]
    public async Task Apply_WhenTheQuestionCannotBeAdded_ShouldWarnAndStoreTheAnalysis()
    {
        var world = await WorldAsync();
        var points = await world.PointsAsync(2);
        _failing.Questions = true;

        var applied = await world.ApplyAsync(points, [Pat("a", points)], [Briefed("a", "Analyser", points)]);

        var key = applied.GetProperty("created")[0].GetString();
        Warnings(applied).ShouldBe([$"{key} was created, but its question could not be added."]);
        await ShouldBeStoredAsync(applied);
    }

    [Test]
    public async Task Apply_WhenTheCommentCannotBeAdded_ShouldWarnAndStoreTheAnalysis()
    {
        var world = await WorldAsync();
        var points = await world.PointsAsync(2);
        var existing = await world.ExistingActionAsync(await world.PointAsync());
        _failing.Comments = true;

        var applied = await world.ApplyAsync(points, [Pat("a", points)], [Briefed("a", "Analyser", points, existing.Key)]);

        Warnings(applied).ShouldBe([$"Evidence was added to {existing.Key}, but its comment could not be added."]);
        await ShouldBeStoredAsync(applied);
    }

    [Test]
    public async Task Apply_WhenThePlannerSkipsAnAction_ShouldAskAndCommentNothing()
    {
        var world = await WorldAsync();
        var points = await world.PointsAsync(3);
        var existing = await world.ExistingActionAsync(await world.PointAsync());
        var patterns = new[] { Pat("a", points[..1]), Pat("b", points[1..2]), Pat("c", points[2..]) };
        var fixes = new[] { Briefed("a", "New one", [points[0], points[0]]), Briefed("b", "Extend", [points[1], points[1]], existing.Key), Briefed("c", "Still made", [points[2], points[2]]) };
        var preview = await world.PreviewAsync(points, patterns, fixes);
        await world.DecideAsync(points[0]);
        await world.DecideAsync(points[1]);

        var applied = await world.ApplyPlanAsync(preview.GetProperty("plan").GetString()!, points, patterns, fixes);

        var key = applied.GetProperty("created").EnumerateArray().ShouldHaveSingleItem().GetString();
        await using var connection = await OpenDatabaseAsync();
        var asked = await connection.QueryAsync<string>("SELECT w.key FROM question q JOIN work_item w ON w.id = q.work_item_id WHERE w.title IN ('New one', 'Still made') AND w.key = @key", new { key });
        asked.ShouldBe([key]);
        (await CommentsAsync(connection, existing.Id)).ShouldBeEmpty();
    }

    private static async Task<List<string>> CommentsAsync(NpgsqlConnection connection, Guid item)
        => [.. await connection.QueryAsync<string>("SELECT body FROM comment WHERE work_item_id = @item", new { item })];

    private async Task ShouldBeStoredAsync(JsonElement applied)
    {
        await using var connection = await OpenDatabaseAsync();
        var stored = await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM retro_analysis WHERE id = @id", new { id = applied.GetProperty("analysis_id").GetGuid() });
        stored.ShouldBe(1);
    }

    private static string?[] Warnings(JsonElement result) => [.. result.GetProperty("warnings").EnumerateArray().Select(warning => warning.GetString())];

    private static (string Code, string? Field) ErrorField(McpReply reply)
    {
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null);
    }

    private static JsonObject Pat(string reference, Guid[] points)
        => new()
        {
            ["ref"] = reference,
            ["kind"] = "problem",
            ["title"] = $"{reference} title",
            ["lesson"] = $"{reference} lesson",
            ["point_ids"] = new JsonArray([.. points.Select(id => JsonValue.Create(id))]),
        };

    private static JsonObject Fx(string pattern, string title, string type, string enforcement = "notCaught")
        => new() { ["pattern_ref"] = pattern, ["title"] = title, ["fix_type"] = type, ["enforcement"] = enforcement, ["reason"] = "Because." };

    // An acting fix with a whole brief, its two examples from the first and last of the points given.
    private static JsonObject Briefed(string pattern, string title, Guid[] points, string? existing = null)
    {
        var fix = Fx(pattern, title, "analyzer");
        fix["existing"] = existing;
        fix["problem"] = "Checks run late.";
        fix["examples"] = new JsonArray(Example(points[0], "It failed\nafter the merge."), Example(points[^1], "It failed in review."));
        fix["options"] = new JsonArray(Option("Run it first", "Before the step.", true), Option("Delete it", "Nothing needs it.", false));
        fix["questions"] = new JsonArray("Who owns it?");
        fix["acceptance_criteria"] = new JsonArray("A late check is not possible");
        return fix;
    }

    private static JsonObject Example(Guid point, string text) => new() { ["point"] = point, ["text"] = text };

    private static JsonObject Option(string name, string description, bool recommended) => new() { ["name"] = name, ["description"] = description, ["recommended"] = recommended };

    private static void Break(JsonObject fix, string broken)
    {
        var examples = fix["examples"]!.AsArray();
        var options = fix["options"]!.AsArray();
        var first = options[0]!;
        var second = options[1]!;
        switch (broken)
        {
            case "blank problem": fix["problem"] = " "; break;
            case "one example": examples.RemoveAt(1); break;
            case "null example": examples.Add((JsonNode?)null); break;
            case "blank example": examples[1]!["text"] = " "; break;
            case "one option": options.RemoveAt(1); break;
            case "seven options":
                for (var index = 0; index < 5; index++)
                {
                    options.Add((JsonNode)Option($"Extra {index}", "Also.", false));
                }

                break;
            case "null option": options.Add((JsonNode?)null); break;
            case "blank name": second["name"] = " "; break;
            case "long name": second["name"] = new string('n', 121); break;
            case "blank description": second["description"] = " "; break;
            case "none recommended": first["recommended"] = false; break;
            case "two recommended": second["recommended"] = true; break;
            case "same name twice": second["name"] = "RUN IT FIRST"; break;
            case "same name once on one line": second["name"] = "Run it\nfirst"; break;
            case "null question": fix["questions"]!.AsArray().Add((JsonNode?)null); break;
            case "blank question": fix["questions"]!.AsArray().Add((JsonNode)" "); break;
            case "null criterion": fix["acceptance_criteria"]!.AsArray().Add((JsonNode?)null); break;
            case "blank criterion": fix["acceptance_criteria"]!.AsArray().Add((JsonNode)" "); break;
            case "no criteria": fix["acceptance_criteria"]!.AsArray().Clear(); break;
            default: throw new ArgumentOutOfRangeException(nameof(broken), broken, "No such case.");
        }
    }

    private async Task<Scenario> WorldAsync()
    {
        var connection = await OpenDatabaseAsync();
        var id = Guid.NewGuid();
        var name = $"Brief {id:N}";
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @project, @name, DATE '2001-01-01', DATE '2001-01-14')", new { id, project = SeedIds.Projects.Ship, name });
        var retro = await new RetroSeed(connection, SeedIds.Projects.Ship).RetroAsync(new RetroSeedRetro(SeedIds.Users.Joel, SprintId: id, AgentName: $"agent-{Guid.NewGuid():N}"));
        return new Scenario(this, connection, id, name, retro);
    }

    // One arranged sprint with its retro, and the calls that preview and apply an analysis of it.
    private sealed class Scenario(RetroActionBriefRecordTests tests, NpgsqlConnection connection, Guid sprintId, string sprintName, Guid sprintRetro)
    {
        private static readonly DateTimeOffset Logged = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

        private string _itemKey = string.Empty;
        private int _position;

        public Task<Guid> PointAsync() => PointAsync(sprintRetro, Logged.AddDays(3));

        // A point of a retro on a task of the sprint, so its label is the task's key.
        public async Task<Guid> ItemPointAsync()
        {
            var task = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").InsertAsync(connection);
            _itemKey = await KeyAsync(task);
            var retro = await new RetroSeed(connection, SeedIds.Projects.Ship)
                .RetroAsync(new RetroSeedRetro(SeedIds.Users.Joel, WorkItemId: task, SprintId: sprintId, AgentName: $"agent-{Guid.NewGuid():N}"));
            return await PointAsync(retro, Logged);
        }

        public async Task<Guid[]> PointsAsync(int count)
        {
            var ids = new List<Guid>();
            for (var index = 0; index < count; index++)
            {
                ids.Add(await PointAsync());
            }

            return [.. ids];
        }

        // The text of the Briefed fix over one ItemPointAsync point and one PointAsync point.
        public string ExpectedSections()
            => $"""
                ## Problem

                Checks run late.

                ## What it looks like

                - **{_itemKey}:** It failed after the merge.
                - **{sprintName} retro:** It failed in review.

                ## Options

                1. **Run it first (recommended).** Before the step.
                2. **Delete it.** Nothing needs it.

                ## Questions to settle

                - Who owns it?

                ## Retro evidence

                2 points from 1 item, logged 2026-03-01 to 2026-03-04. They are quoted under Why this exists.
                """.ReplaceLineEndings("\n");

        public Task DecideAsync(Guid point)
            => connection.ExecuteAsync(
                "UPDATE retro_point SET not_needed_reason = 'Decided elsewhere', decided_by_user_id = @user, decided_at = now() WHERE id = @point", new { point, user = SeedIds.Users.Joel });

        public async Task<(Guid Id, string Key)> ExistingActionAsync(params Guid[] points)
        {
            var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("action").WithTitle($"Open {Guid.NewGuid():N}").WithStateNamed("New").InsertAsync(connection);
            await new RetroSeed(connection, SeedIds.Projects.Ship).ActionAsync(new RetroSeedAction(id, PointIds: points));
            return (id, await KeyAsync(id));
        }

        public async Task<McpReply> PreviewRawAsync(Guid[] points, JsonObject[] patterns, JsonObject[] fixes)
            => await tests.CallToolAsync(await tests.TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", Arguments(points, patterns, fixes, null));

        public async Task<JsonElement> PreviewAsync(Guid[] points, JsonObject[] patterns, JsonObject[] fixes)
        {
            var reply = await PreviewRawAsync(points, patterns, fixes);
            reply.IsToolError().ShouldBeFalse(reply.Body);
            return reply.Structured();
        }

        public async Task<JsonElement> ApplyAsync(Guid[] points, JsonObject[] patterns, JsonObject[] fixes)
            => await ApplyPlanAsync((await PreviewAsync(points, patterns, fixes)).GetProperty("plan").GetString()!, points, patterns, fixes);

        public async Task<JsonElement> ApplyPlanAsync(string plan, Guid[] points, JsonObject[] patterns, JsonObject[] fixes)
        {
            var reply = await tests.CallToolAsync(await tests.TokenAsync(TestUser.Joel, ReadWritePlan), "record_retro_analysis", Arguments(points, patterns, fixes, plan));
            reply.IsToolError().ShouldBeFalse(reply.Body);
            return reply.Structured();
        }

        private string Arguments(Guid[] points, JsonObject[] patterns, JsonObject[] fixes, string? plan)
            => JsonSerializer.Serialize(new
            {
                project = "SHIP",
                sprint = sprintName,
                embedding_model = "e5-test",
                report_markdown = "# Report",
                points = points.Select(id => new { id, outcome = "clustered", generic = "A generic lesson." }),
                patterns,
                fixes,
                plan,
            });

        private Task<Guid> PointAsync(Guid retro, DateTimeOffset logged)
            => new RetroSeed(connection, SeedIds.Projects.Ship)
                .PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, $"Point {Guid.NewGuid():N}", Position: _position++, CreatedAt: logged));

        private async Task<string> KeyAsync(Guid id) => await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
    }

    private sealed class FailingWrites
    {
        public bool Questions { get; set; }

        public bool Comments { get; set; }
    }

    // The real question writes, except that asking fails while the switch is on.
    private sealed class SwitchableQuestionWrites(IQuestionWrites inner, FailingWrites failing) : IQuestionWrites
    {
        public Task<AskedQuestion> AskAsync(Guid workItemId, string text, IReadOnlyList<string>? options = null, CancellationToken cancellationToken = default)
            => failing.Questions ? throw new InvalidOperationException("The question could not be written.") : inner.AskAsync(workItemId, text, options, cancellationToken);

        public Task<Guid> AnswerAsync(Guid workItemId, int number, string body, CancellationToken cancellationToken = default) => inner.AnswerAsync(workItemId, number, body, cancellationToken);

        public Task WithdrawAsync(Guid workItemId, int number, CancellationToken cancellationToken = default) => inner.WithdrawAsync(workItemId, number, cancellationToken);
    }

    // The real comment store, except that adding a comment fails while the switch is on.
    private sealed class SwitchableCommentStore(ICommentStore inner, FailingWrites failing) : ICommentStore
    {
        public Task<IReadOnlyList<CommentDto>> ListAsync(Guid workItemId, CancellationToken cancellationToken = default) => inner.ListAsync(workItemId, cancellationToken);

        public Task<CommentDto> AddAsync(Guid workItemId, CommentCreate create, CancellationToken cancellationToken = default)
            => failing.Comments ? throw new InvalidOperationException("The comment could not be written.") : inner.AddAsync(workItemId, create, cancellationToken);

        public Task<CommentDto> AddAsAgentAsync(Guid workItemId, CommentCreate create, string agentName, Guid authorId, CancellationToken cancellationToken = default)
            => inner.AddAsAgentAsync(workItemId, create, agentName, authorId, cancellationToken);

        public Task<CommentDto> AddAsAgentAsync(Guid workItemId, CommentCreate create, string agentName, Guid authorId, DbTransaction transaction, CancellationToken cancellationToken = default)
            => inner.AddAsAgentAsync(workItemId, create, agentName, authorId, transaction, cancellationToken);

        public Task<CommentDto> AddInTransactionAsync(Guid workItemId, CommentCreate create, string? agentName, Guid authorId, DbTransaction transaction, CancellationToken cancellationToken = default)
            => inner.AddInTransactionAsync(workItemId, create, agentName, authorId, transaction, cancellationToken);

        public Task<CommentDto> EditAsync(Guid id, CommentEdit edit, CancellationToken cancellationToken = default) => inner.EditAsync(id, edit, cancellationToken);

        public Task ArchiveAsync(Guid id, CancellationToken cancellationToken = default) => inner.ArchiveAsync(id, cancellationToken);

        public Task<CommentDto> SupersedeAsync(Guid id, CancellationToken cancellationToken = default) => inner.SupersedeAsync(id, cancellationToken);

        public Task<Guid> ImportAsync(Guid workItemId, ImportedComment comment, CancellationToken cancellationToken = default) => inner.ImportAsync(workItemId, comment, cancellationToken);
    }
}
