using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Inbox;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Delays;

// IDelayQuestions on the real host and database. Every test arranges its own sprint.
[TestFixture]
public class DelayQuestionsTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private sealed record Stored(Guid Id, string Text, string State, string Options);

    [Test]
    public async Task Ask_WhenTheSprintHasACloser_ShouldAssignTheItemToThem()
    {
        var sprint = await NewSprintAsync("Closer sprint", SeedIds.Users.Priya);
        var delay = Delay("SHIP-901", FeatureDelayKind.WaitingForMerge);

        var asked = await AskAsync(sprint, delay);

        await using var connection = await OpenDatabaseAsync();
        var item = await connection.QuerySingleAsync<(string Title, string Type, Guid? Assignee)>(
            "SELECT title, type, assigned_to FROM work_item WHERE key = @key", new { key = asked!.ItemKey });
        item.ShouldBe(("Closer sprint: delays to explain", "bau", SeedIds.Users.Priya));
        var question = (await QuestionsAsync(asked.ItemKey)).ShouldHaveSingleItem();
        asked.Questions.ShouldBe([new DelayQuestion(delay.FeatureId, delay.Kind, question.Id)]);
        question.Text.ShouldStartWith("SHIP-901, waiting for merge: ");
        question.Options.ShouldBe("[]");
    }

    [Test]
    public async Task Ask_WhenTheCloserLeftTheProject_ShouldUseTheFallback()
    {
        await using var connection = await OpenDatabaseAsync();
        var leaver = await new AppUserBuilder().WithName("Lena Leaver").InsertAsync(connection);
        await connection.ExecuteAsync(
            "INSERT INTO project_member (id, project_id, user_id, role, archived_at) VALUES (@id, @project, @leaver, 'member', now())",
            new { id = Guid.NewGuid(), project = SeedIds.Projects.Ship, leaver });
        var sprint = await NewSprintAsync("Leaver sprint", leaver);

        var asked = await AskAsync(sprint, Delay("SHIP-902", FeatureDelayKind.Blocked));

        (await connection.ExecuteScalarAsync<Guid?>("SELECT assigned_to FROM work_item WHERE key = @key", new { key = asked!.ItemKey }))
            .ShouldBe(SeedIds.Users.Joel);
    }

    [Test]
    public async Task Ask_WhenTwoDelays_ShouldPutBothOnOneItem()
    {
        var sprint = await NewSprintAsync("Two delays sprint", null);
        var merge = Delay("SHIP-903", FeatureDelayKind.WaitingForMerge);
        var tasks = Delay("SHIP-903", FeatureDelayKind.BetweenTasks);

        var asked = await AskAsync(sprint, merge, tasks);

        var questions = await QuestionsAsync(asked!.ItemKey);
        questions.Count.ShouldBe(2);
        asked.Questions.ShouldBe(
            [new DelayQuestion(merge.FeatureId, merge.Kind, questions[0].Id), new DelayQuestion(tasks.FeatureId, tasks.Kind, questions[1].Id)]);
        (await ItemCountAsync("Two delays sprint")).ShouldBe(1);
    }

    [Test]
    public async Task Ask_WhenAskedAgain_ShouldReuseTheItemAndNotRepeatAQuestion()
    {
        var sprint = await NewSprintAsync("Asked twice sprint", SeedIds.Users.Priya);
        var delay = Delay("SHIP-904", FeatureDelayKind.WaitingForMerge);
        var first = await AskAsync(sprint, delay);

        var second = await AskAsync(sprint, delay);

        second!.ItemKey.ShouldBe(first!.ItemKey);
        second.Questions.ShouldBe(first.Questions);
        (await QuestionsAsync(first.ItemKey)).Count.ShouldBe(1);
        (await ItemCountAsync("Asked twice sprint")).ShouldBe(1);
    }

    [Test]
    public async Task Ask_WhenNothingWasStored_ShouldStillReuse()
    {
        var sprint = await NewSprintAsync("Never stored sprint", SeedIds.Users.Priya);
        var delay = Delay("SHIP-905", FeatureDelayKind.WaitingForMerge);
        var first = await AskAsync(sprint, delay);
        await using var connection = await OpenDatabaseAsync();
        var later = delay with { Hours = 30, Label = "1.3 days", ShareOfBuild = 0.6 };

        var open = await AskAsync(sprint, later);
        await AnswerAsync(first!.ItemKey, 1);

        var answered = await AskAsync(sprint, later);
        await connection.ExecuteAsync("UPDATE question SET state = 'withdrawn' WHERE id = @id", new { id = first.Questions[0].QuestionId });
        var withdrawn = await AskAsync(sprint, later);

        open!.Questions.ShouldBe(first.Questions);
        answered!.Questions.ShouldBe(first.Questions);
        withdrawn!.ItemKey.ShouldBe(first.ItemKey);
        withdrawn.Questions[0].QuestionId.ShouldNotBe(first.Questions[0].QuestionId);
        (await QuestionsAsync(first.ItemKey)).Count.ShouldBe(2);
    }

    // A held project lock stops the first call in the middle of making the item, so the second one is certainly running beside it.
    [Test]
    [CancelAfter(60000)]
    public async Task Ask_WhenTwoCallsOverlap_ShouldMakeOneItemAndOneQuestion(CancellationToken cancellationToken)
    {
        var sprint = await NewSprintAsync("Overlapping sprint", SeedIds.Users.Priya);
        var delay = Delay("SHIP-907", FeatureDelayKind.WaitingForMerge);
        await using var connection = await OpenDatabaseAsync();
        await using var projectRow = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync("SELECT id FROM project WHERE id = @id FOR UPDATE", new { id = SeedIds.Projects.Ship }, projectRow);

        var first = AskAsync(sprint, delay);
        var second = AskAsync(sprint, delay);
        await WaitForBlockedCallsAsync(2, cancellationToken);
        await projectRow.CommitAsync(cancellationToken);
        var asked = await Task.WhenAll(first, second);

        asked[1]!.ItemKey.ShouldBe(asked[0]!.ItemKey);
        asked[1]!.Questions.ShouldBe(asked[0]!.Questions);
        (await ItemCountAsync("Overlapping sprint")).ShouldBe(1);
        (await QuestionsAsync(asked[0]!.ItemKey)).Count.ShouldBe(1);
    }

    [Test]
    public async Task Ask_WhenNothingIsUnexplained_ShouldMakeNoItem()
    {
        var sprint = await NewSprintAsync("Explained sprint", SeedIds.Users.Priya);

        var asked = await AskAsync(sprint);

        asked.ShouldBeNull();
        (await ItemCountAsync("Explained sprint")).ShouldBe(0);
    }

    [Test]
    public async Task Inbox_WhenADelayIsAsked_ShouldShowItToTheCloser()
    {
        var sprint = await NewSprintAsync("Inbox sprint", SeedIds.Users.Joel);
        Host.ActAs(SeedIds.Users.Priya);

        var asked = await AskWithFallbackAsync(SeedIds.Users.Priya, sprint, Delay("SHIP-906", FeatureDelayKind.WaitingForMerge));

        var inbox = await Client.GetFromJsonAsync<InboxDto>($"api/projects/{SeedIds.Projects.Ship}/inbox", Wire);
        var row = inbox!.Items.Single(item => item.Key == asked!.ItemKey);
        row.Asks.ShouldHaveSingleItem().Question.ShouldNotBeNull();
    }

    [Test]
    public async Task Ask_WhenTheSprintClosesAfterTheFirstAnalysis_ShouldMoveTheItemToTheCloser()
    {
        var sprint = await NewSprintAsync("Closed later sprint", null);
        var delay = Delay("SHIP-908", FeatureDelayKind.WaitingForMerge);
        var first = await AskWithFallbackAsync(SeedIds.Users.Priya, sprint, delay);
        await CloseByAsync(sprint, SeedIds.Users.Joel);

        var second = await AskWithFallbackAsync(SeedIds.Users.Priya, sprint, delay);

        second!.Questions.ShouldBe(first!.Questions);
        (await AssigneeAsync(second.ItemKey)).ShouldBe(SeedIds.Users.Joel);
        var inbox = await Client.GetFromJsonAsync<InboxDto>($"api/projects/{SeedIds.Projects.Ship}/inbox", Wire);
        inbox!.Items.Single(item => item.Key == second.ItemKey).Asks.ShouldHaveSingleItem().Question.ShouldNotBeNull();
    }

    [Test]
    public async Task Ask_WhenTheAssigneeLeftTheProject_ShouldReassignTheItem()
    {
        var leaver = await NewMemberAsync("Lou Leaving");
        var sprint = await NewSprintAsync("Assignee left sprint", null);
        var delay = Delay("SHIP-909", FeatureDelayKind.WaitingForMerge);
        var first = await AskAsync(sprint, delay);
        await AssignByPersonAsync(first!.ItemKey, leaver);
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project_member SET archived_at = now() WHERE user_id = @leaver", new { leaver });

        await AskAsync(sprint, delay);

        (await AssigneeAsync(first.ItemKey)).ShouldBe(SeedIds.Users.Joel);
    }

    [Test]
    public async Task Ask_WhenAPersonReassignedTheItem_ShouldKeepTheirChoice()
    {
        var chosen = await NewMemberAsync("Cam Chosen");
        var sprint = await NewSprintAsync("Chosen owner sprint", SeedIds.Users.Priya);
        var delay = Delay("SHIP-910", FeatureDelayKind.WaitingForMerge);
        var first = await AskAsync(sprint, delay);
        await AssignByPersonAsync(first!.ItemKey, chosen);

        await AskAsync(sprint, delay);

        (await AssigneeAsync(first.ItemKey)).ShouldBe(chosen);
    }

    [Test]
    public async Task Ask_WhenTheItemAndSprintWereRenamed_ShouldFindItThroughTheStoredQuestion()
    {
        var sprint = await NewSprintAsync("Renamed sprint", SeedIds.Users.Priya);
        var delay = Delay("SHIP-911", FeatureDelayKind.WaitingForMerge);
        var first = await AskAsync(sprint, delay);
        await using var connection = await OpenDatabaseAsync();
        var analysis = Guid.NewGuid();
        await connection.ExecuteAsync(
            """
            INSERT INTO retro_analysis (id, project_id, scope_kind, sprint_id, created_by_user_id, agent_name, embedding_model, report_markdown)
            VALUES (@analysis, @project, 'sprint', @sprint, @user, 'Test agent', 'test-model', 'Test analysis.');
            INSERT INTO retro_analysis_delay (id, analysis_id, feature_id, kind, hours, share_of_build, label, question_id)
            VALUES (@id, @analysis, @feature, 'waitingForMerge', 10.7, 0.43, '10.7 h', @question);
            """,
            new
            {
                analysis, project = SeedIds.Projects.Ship, sprint, user = SeedIds.Users.Joel, id = Guid.NewGuid(),
                feature = SeedIds.WorkItems.Ship104, question = first!.Questions[0].QuestionId,
            });
        await connection.ExecuteAsync("UPDATE work_item SET title = 'Why we waited' WHERE key = @key", new { key = first.ItemKey });
        await connection.ExecuteAsync("UPDATE sprint SET name = 'Renamed again sprint' WHERE id = @sprint", new { sprint });

        var second = await AskAsync(sprint, delay);

        second!.ItemKey.ShouldBe(first.ItemKey);
        second.Questions.ShouldBe(first.Questions);
        (await ItemCountAsync("Renamed again sprint")).ShouldBe(0);
    }

    private async Task<Guid> NewMemberAsync(string name)
    {
        await using var connection = await OpenDatabaseAsync();
        var user = await new AppUserBuilder().WithName(name).InsertAsync(connection);
        await connection.ExecuteAsync(
            "INSERT INTO project_member (id, project_id, user_id, role) VALUES (@id, @project, @user, 'member')",
            new { id = Guid.NewGuid(), project = SeedIds.Projects.Ship, user });
        return user;
    }

    private async Task CloseByAsync(Guid sprintId, Guid userId)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE sprint SET closed_by = @userId WHERE id = @sprintId", new { sprintId, userId });
    }

    private async Task<Guid?> AssigneeAsync(string itemKey)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.ExecuteScalarAsync<Guid?>("SELECT assigned_to FROM work_item WHERE key = @itemKey", new { itemKey });
    }

    // As a signed-in person does it, so the history names them.
    private async Task AssignByPersonAsync(string itemKey, Guid assignee)
    {
        await using var connection = await OpenDatabaseAsync();
        var itemId = await connection.QuerySingleAsync<Guid>("SELECT id FROM work_item WHERE key = @itemKey", new { itemKey });
        await using var scope = Host.Services.CreateAsyncScope();
        var workItems = scope.ServiceProvider.GetRequiredService<IWorkItemStore>();
        var item = await workItems.GetAsync(itemId);
        await workItems.PatchAsync(itemId, new WorkItemPatch(item.Revision, new WorkItemChanges { Assignee = new(assignee) }), WriteOptions.User);
    }

    private static FeatureDelay Delay(string featureKey, FeatureDelayKind kind)
        => new(
            Guid.NewGuid(), featureKey, "Payments", kind, 10.7, "10.7 h", 0.43,
            [new FeatureDelayWait(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddHours(10.7), 10.7, "10.7 h", null, ["SHIP-1"])]);

    private Task<DelayQuestionsAsked?> AskAsync(Guid sprintId, params FeatureDelay[] delays)
        => AskWithFallbackAsync(SeedIds.Users.Joel, sprintId, delays);

    private async Task<DelayQuestionsAsked?> AskWithFallbackAsync(Guid fallbackOwner, Guid sprintId, params FeatureDelay[] delays)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDelayQuestions>()
            .AskAsync(SeedIds.Projects.Ship, sprintId, fallbackOwner, delays, CancellationToken.None);
    }

    private async Task AnswerAsync(string itemKey, int number)
    {
        await using var connection = await OpenDatabaseAsync();
        var itemId = await connection.QuerySingleAsync<Guid>("SELECT id FROM work_item WHERE key = @itemKey", new { itemKey });
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IQuestionWrites>().AnswerAsync(itemId, number, "The review waited.");
    }

    // Both calls are inside the database, waiting for a lock: one for the project row, the other behind it.
    private async Task WaitForBlockedCallsAsync(int calls, CancellationToken cancellationToken)
    {
        await using var connection = await OpenDatabaseAsync();
        while (await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") < calls)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
        }
    }

    private async Task<Guid> NewSprintAsync(string name, Guid? closedBy)
    {
        await using var connection = await OpenDatabaseAsync();
        var id = Guid.NewGuid();
        await connection.ExecuteAsync(
            """
            INSERT INTO sprint (id, project_id, name, start_date, end_date, closed_by)
            VALUES (@id, @project, @name, DATE '2026-01-05', DATE '2026-01-16', @closedBy)
            """,
            new { id, project = SeedIds.Projects.Ship, name, closedBy });
        return id;
    }

    private async Task<IReadOnlyList<Stored>> QuestionsAsync(string itemKey)
    {
        await using var connection = await OpenDatabaseAsync();
        return [.. await connection.QueryAsync<Stored>(
            """
            SELECT q.id AS Id, q.text AS Text, q.state AS State, q.options::text AS Options
            FROM question q JOIN work_item wi ON wi.id = q.work_item_id
            WHERE wi.key = @itemKey ORDER BY q.number
            """,
            new { itemKey })];
    }

    private async Task<long> ItemCountAsync(string sprintName)
    {
        await using NpgsqlConnection connection = await OpenDatabaseAsync();
        return await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM work_item WHERE title = @title", new { title = $"{sprintName}: delays to explain" });
    }
}
