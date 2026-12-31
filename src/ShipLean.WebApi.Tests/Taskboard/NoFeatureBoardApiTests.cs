using System.Net;
using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Taskboard;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Taskboard;

// The No Feature board over NoFeatureArrangement: what its read holds, and what its moves write. Each test has a project of its own.
[TestFixture]
public class NoFeatureBoardApiTests : ApiFixture
{
    [Test]
    public async Task NoFeatureBoard_WhenReadingTheArrangement_ShouldGiveItsSummaryAndRows()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBA");

        var view = await ViewAsync(work);

        view.Summary.ShouldBe(NoFeatureArrangement.Summary);
        // Open first, then closed; the loose tasks row last.
        view.Rows.Select(r => r.Parent?.Id).ShouldBe([work.Story, work.ResolvedBug, work.StoryUnderRemovedFeature, work.Bug, null]);
        view.Rows.Select(r => r.Parent?.Parent).ShouldAllBe(parent => parent == null);
        Tasks(view.Rows[0]).Select(t => t.Id).ShouldBe([work.StoryTask]);
        Tasks(view.Rows[2]).Select(t => t.Id).ShouldBe([work.TaskOfStoryUnderRemovedFeature]);
        Tasks(view.Rows[^1]).Select(t => t.Id).ShouldBe([work.LooseTask, work.TaskUnderRemovedStory], ignoreOrder: true);
        Tasks(view.Rows[^1]).ShouldAllBe(task => task.Parent == null);
    }

    [Test]
    public async Task NoFeatureBoard_WhenStoryHasAFeature_ShouldNotShowIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBB");

        var view = await ViewAsync(work);

        var rows = view.Rows.Select(r => r.Parent?.Id).ToList();
        rows.ShouldContain(work.Story);
        rows.ShouldNotContain(work.StoryUnderFeature);
    }

    [Test]
    public async Task NoFeatureBoard_WhenTaskIsLooseAndOnAnOldSprint_ShouldShowIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBC");
        (await SprintOfAsync(connection, work.LooseTask)).ShouldBe(work.OldSprint);

        var view = await ViewAsync(work);

        Tasks(view.Rows[^1]).Select(t => t.Id).ShouldContain(work.LooseTask);
    }

    [Test]
    public async Task NoFeatureBoard_WhenActionItemIsOpen_ShouldNotShowIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBD");

        var view = await ViewAsync(work);

        var rows = view.Rows.Select(r => r.Parent?.Id).ToList();
        rows.ShouldContain(work.Bug);
        rows.ShouldNotContain(work.ActionItem);
    }

    [Test]
    public async Task NoFeatureBoard_WhenItemIsInTriage_ShouldNotShowItOrMoveItsTask()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBR");
        var active = await TaskStateAsync(connection, work, "inProgress");

        var view = await ViewAsync(work);
        using var move = await PostMoveAsync(Api, work, new(work.TriageTask, 1, active, null, null));

        view.Summary.ShouldBe(NoFeatureArrangement.Summary);
        var rows = view.Rows.Select(r => r.Parent?.Id).ToList();
        rows.ShouldContain(work.Story);
        rows.ShouldNotContain(work.TriageStory);
        rows.ShouldNotContain(work.TriageBug);
        view.Rows.SelectMany(Tasks).Select(t => t.Id).ShouldNotContain(work.TriageTask);
        (await ApiClient.ReadApiErrorAsync(move, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task NoFeatureBoard_WhenALiveFeatureIsAboveARemovedOne_ShouldLeaveItsStoryToThatFeaturesBoard()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBS");
        var active = await TaskStateAsync(connection, work, "inProgress");

        var view = await ViewAsync(work);
        var featureView = await FeatureViewAsync(connection, work);
        using var move = await PostMoveAsync(Api, work, new(work.NestedTask, 1, active, null, null));

        view.Summary.ShouldBe(NoFeatureArrangement.Summary);
        view.Rows.Select(r => r.Parent?.Id).ShouldNotContain(work.NestedStory);
        featureView.Rows.Select(r => r.Parent.Id).ShouldContain(work.NestedStory);
        (await ApiClient.ReadApiErrorAsync(move, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task NoFeatureBoard_WhenRemovedStoryHasALiveFeature_ShouldKeepItsTaskLoose()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBT");
        var removed = await new WorkItemBuilder(work.ProjectId).WithType("story").WithParent(work.Feature).WithStateNamed("Removed").InsertAsync(connection);
        var task = await new WorkItemBuilder(work.ProjectId).WithType("task").WithParent(removed).InsertAsync(connection);

        var view = await ViewAsync(work);
        var featureView = await FeatureViewAsync(connection, work);

        Tasks(view.Rows[^1]).Select(t => t.Id).ShouldContain(task);
        var onFeatureBoard = featureView.Rows.SelectMany(r => r.Cells).SelectMany(c => c.Tasks).Select(t => t.Id).ToList();
        onFeatureBoard.ShouldContain(work.NestedTask);
        onFeatureBoard.ShouldNotContain(task);
    }

    [Test]
    public async Task NoFeatureBoard_WhenNothingIsLoose_ShouldKeepAnEmptyLooseRow()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBE");
        await connection.ExecuteAsync(
            "UPDATE work_item SET parent_id = @story, parent_type = 'story' WHERE id = ANY(@ids)",
            new { story = work.Story, ids = new[] { work.LooseTask, work.TaskUnderRemovedStory } });

        var view = await ViewAsync(work);

        view.Rows[^1].Parent.ShouldBeNull();
        Tasks(view.Rows[^1]).ShouldBeEmpty();
        view.Summary.LooseTasks.ShouldBe(0);
    }

    [Test]
    public async Task NoFeatureBoard_WhenProjectEstimatesInTokens_ShouldTotalTokensAndShowNoPoints()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBF");
        await ProjectEstimates.UseTokensAsync(connection, work.ProjectId);
        await connection.ExecuteAsync(
            "UPDATE work_item SET estimate_tokens = 40000 WHERE id = ANY(@ids)", new { ids = new[] { work.Story, work.Bug, work.StoryUnderFeature } });

        var view = await ViewAsync(work);

        // The story and the closed bug: 80k, 40k of it left. The Resolved bug and the orphaned story have none of their own
        // or under them. The story with a Feature is on no total here.
        view.Summary.Tokens.ShouldBe(new(80000, 40000, 2));
        view.Summary.PointsTotal.ShouldBeNull();
        view.Summary.PointsDone.ShouldBeNull();
        view.Summary.PointsInProgress.ShouldBeNull();
    }

    [Test]
    public async Task MoveTask_WhenLooseOnNoFeatureBoard_ShouldKeepItsState()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBG");
        var active = await TaskStateAsync(connection, work, "inProgress");

        var result = await MoveAsync(work, new(work.LooseTask, 1, active, null, null));

        result.ParentId.ShouldBeNull();
        var task = Tasks((await ViewAsync(work)).Rows[^1]).Single(t => t.Id == work.LooseTask);
        task.State.Id.ShouldBe(active);
        (await ParentOfAsync(connection, work.LooseTask)).ShouldBeNull();
    }

    [Test]
    public async Task MoveTask_WhenItsParentIsRemoved_ShouldMoveAsLoose()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBH");
        var active = await TaskStateAsync(connection, work, "inProgress");

        var result = await MoveAsync(work, new(work.TaskUnderRemovedStory, 1, active, null, null));

        result.ParentId.ShouldBeNull();
        Tasks((await ViewAsync(work)).Rows[^1]).Single(t => t.Id == work.TaskUnderRemovedStory).State.Id.ShouldBe(active);
        // A drop that stays in its row writes no parent.
        (await ParentOfAsync(connection, work.TaskUnderRemovedStory)).ShouldBe(work.RemovedStory);
    }

    [Test]
    public async Task MoveTask_WhenUnderAStoryOfARemovedFeature_ShouldMove()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBI");
        var done = await TaskStateAsync(connection, work, "completed");

        var result = await MoveAsync(work, new(work.TaskOfStoryUnderRemovedFeature, 1, done, null, null));

        result.ParentId.ShouldBe(work.StoryUnderRemovedFeature);
        result.OfferResolve.ShouldBeTrue();
        (await ParentOfAsync(connection, work.StoryUnderRemovedFeature)).ShouldBe(work.RemovedFeature);
    }

    [Test]
    public async Task MoveTask_WhenDroppedOnAnotherRow_ShouldChangeItsParent()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBJ");
        var active = await TaskStateAsync(connection, work, "inProgress");

        var under = await MoveAsync(work, new(work.LooseTask, 1, active, new(TaskboardGrouping.Stories, work.StoryUnderRemovedFeature), null));
        var loose = await MoveAsync(work, new(work.StoryTask, 1, active, new(TaskboardGrouping.Stories, null), null));

        under.ParentId.ShouldBe(work.StoryUnderRemovedFeature);
        loose.ParentId.ShouldBeNull();
        (await ParentOfAsync(connection, work.LooseTask)).ShouldBe(work.StoryUnderRemovedFeature);
        (await ParentOfAsync(connection, work.StoryTask)).ShouldBeNull();
    }

    [Test]
    public async Task MoveTask_WhenOnAnOldSprint_ShouldKeepThatSprint()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBK");
        await connection.ExecuteAsync("UPDATE work_item SET sprint_id = @OldSprint WHERE id = @StoryTask", work);
        var active = await TaskStateAsync(connection, work, "inProgress");

        await MoveAsync(work, new(work.LooseTask, 1, active, null, null));
        await MoveAsync(work, new(work.StoryTask, 1, active, new(TaskboardGrouping.Stories, null), null));

        (await SprintOfAsync(connection, work.LooseTask)).ShouldBe(work.OldSprint);
        (await SprintOfAsync(connection, work.StoryTask)).ShouldBe(work.OldSprint);
    }

    [Test]
    public async Task MoveTask_WhenItIsNotOnTheBoard_ShouldBeNotFound()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBL");
        var active = await TaskStateAsync(connection, work, "inProgress");
        var featureTask = await new WorkItemBuilder(work.ProjectId).WithType("task").WithParent(work.StoryUnderFeature).InsertAsync(connection);
        var actionTask = await new WorkItemBuilder(work.ProjectId).WithType("task").WithParent(work.ActionItem).InsertAsync(connection);

        using var ofAFeature = await PostMoveAsync(Api, work, new(featureTask, 1, active, null, null));
        using var ofAnAction = await PostMoveAsync(Api, work, new(actionTask, 1, active, null, null));

        (await ApiClient.ReadApiErrorAsync(ofAFeature, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        (await ApiClient.ReadApiErrorAsync(ofAnAction, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task MoveTask_WhenTheRowIsNotOnTheBoard_ShouldBeNotFound()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBM");
        var active = await TaskStateAsync(connection, work, "inProgress");

        foreach (var row in new TaskboardMoveRow[] { new(TaskboardGrouping.Stories, work.StoryUnderFeature), new(TaskboardGrouping.Stories, work.ActionItem), new(TaskboardGrouping.Stories, work.TaskUnderRemovedStory), new(TaskboardGrouping.Stories, work.TriageStory), new(TaskboardGrouping.People, SeedIds.Users.Priya) })
        {
            using var response = await PostMoveAsync(Api, work, new(work.LooseTask, 1, active, row, null));
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound, row.ToString());
        }

        (await connection.ExecuteScalarAsync<int>("SELECT revision FROM work_item WHERE id = @LooseTask", work)).ShouldBe(1);
    }

    [Test]
    public async Task MoveTask_WhenStartedWhileASprintRuns_ShouldWriteNoSprint()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBU");
        var running = Guid.NewGuid();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@running, @ProjectId, 'Running', CURRENT_DATE - 3, CURRENT_DATE + 3)",
            new { running, work.ProjectId });
        var active = await TaskStateAsync(connection, work, "inProgress");
        // The sprint does take a story that is started, so it is running.
        var story = await CreateAsync(work, WorkItemTypeId.Story, null);
        var storyActive = await connection.ExecuteScalarAsync<Guid>(
            "SELECT id FROM state WHERE project_id = @ProjectId AND type = 'story' AND name = 'Active'", new { work.ProjectId });
        using var started = await Api.PatchJsonAsync($"api/work-items/{story}", new { expectedRevision = 1, changes = new { state = new { value = storyActive } } });
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        (await SprintOfAsync(connection, story)).ShouldBe(running);

        await MoveAsync(work, new(work.TaskUnderRemovedStory, 1, active, null, null));
        await MoveAsync(work, new(work.StoryTask, 1, active, null, null));

        (await SprintOfAsync(connection, work.TaskUnderRemovedStory)).ShouldBeNull();
        (await SprintOfAsync(connection, work.StoryTask)).ShouldBeNull();
    }

    [Test]
    public async Task MoveTask_WhenSomeoneElseChangedIt_ShouldConflict()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBN");
        await AddMemberAsync(connection, work, SeedIds.Users.Priya);
        var active = await TaskStateAsync(connection, work, "inProgress");
        var done = await TaskStateAsync(connection, work, "completed");
        using var first = await PostMoveAsync(Api.ActingAs(TestUser.Priya), work, new(work.LooseTask, 1, active, null, null));
        first.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var stale = await PostMoveAsync(Api, work, new(work.LooseTask, 1, done, null, null));

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var conflict = JsonSerializer.Deserialize<ConflictDto>(await stale.Content.ReadAsStringAsync(), TaskboardWire.Options)!;
        conflict.Code.ShouldBe(ApiErrorCodes.Conflict);
        conflict.Current.Revision.ShouldBe(2);
        (await connection.ExecuteScalarAsync<Guid>("SELECT state_id FROM work_item WHERE id = @LooseTask", work)).ShouldBe(active);
    }

    [Test]
    public async Task MoveTask_WhenNoLongerAMember_ShouldBeRefused()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBO");
        await AddMemberAsync(connection, work, SeedIds.Users.Priya);
        var active = await TaskStateAsync(connection, work, "inProgress");
        var done = await TaskStateAsync(connection, work, "completed");
        using var asMember = await PostMoveAsync(Api.ActingAs(TestUser.Priya), work, new(work.LooseTask, 1, active, null, null));
        asMember.StatusCode.ShouldBe(HttpStatusCode.OK);
        await connection.ExecuteAsync(
            "UPDATE project_member SET archived_at = now() WHERE project_id = @ProjectId AND user_id = @user", new { work.ProjectId, user = SeedIds.Users.Priya });

        using var removed = await PostMoveAsync(Api.ActingAs(TestUser.Priya), work, new(work.LooseTask, 2, done, null, null));

        (await ApiClient.ReadApiErrorAsync(removed, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        (await connection.ExecuteScalarAsync<Guid>("SELECT state_id FROM work_item WHERE id = @LooseTask", work)).ShouldBe(active);
    }

    [Test]
    public async Task AssignAndReorder_WhenOnNoFeatureBoard_ShouldPersist()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBP");
        var proposed = await TaskStateAsync(connection, work, "proposed");

        // The two loose tasks have different saved parents (none, and a Removed story) and still order against each other.
        await MoveAsync(work, new(work.TaskUnderRemovedStory, 1, proposed, null, work.LooseTask));
        var first = Tasks((await ViewAsync(work)).Rows[^1]).Select(t => t.Id).ToList();
        await MoveAsync(work, new(work.LooseTask, 1, proposed, null, work.TaskUnderRemovedStory));
        var second = Tasks((await ViewAsync(work)).Rows[^1]).Select(t => t.Id).ToList();
        await MoveAsync(work, new(work.LooseTask, 1, proposed, new(TaskboardGrouping.People, SeedIds.Users.Joel), null));
        var view = await ViewAsync(work);

        first.ShouldBe([work.TaskUnderRemovedStory, work.LooseTask]);
        second.ShouldBe([work.LooseTask, work.TaskUnderRemovedStory]);
        Tasks(view.Rows[^1]).Single(t => t.Id == work.LooseTask).Assignee!.Id.ShouldBe(SeedIds.Users.Joel);
        view.PeopleRows.Single(r => r.Person?.Id == SeedIds.Users.Joel).Cells.SelectMany(c => c.Tasks).Select(t => t.Id).ShouldBe([work.LooseTask]);
    }

    [Test]
    public async Task AddWork_WhenOnNoFeatureBoard_ShouldStayThereAfterReload()
    {
        await using var connection = await OpenDatabaseAsync();
        var work = await ArrangeAsync(connection, "NBQ");

        var story = await CreateAsync(work, WorkItemTypeId.Story, null);
        var bug = await CreateAsync(work, WorkItemTypeId.Bug, null);
        var loose = await CreateAsync(work, WorkItemTypeId.Task, null);
        var under = await CreateAsync(work, WorkItemTypeId.Task, story);
        var view = await ViewAsync(work);

        view.Rows.Select(r => r.Parent?.Id).ShouldContain(bug);
        Tasks(view.Rows.Single(r => r.Parent?.Id == story)).Select(t => t.Id).ShouldBe([under]);
        Tasks(view.Rows[^1]).Select(t => t.Id).ShouldContain(loose);
    }

    private async Task<NoFeatureArrangement> ArrangeAsync(NpgsqlConnection connection, string key)
        => await NoFeatureArrangement.InsertAsync(Api, connection, key);

    private Task<NoFeatureBoardViewDto> ViewAsync(NoFeatureArrangement work)
        => Api.GetAsync<NoFeatureBoardViewDto>($"api/projects/{work.ProjectId}/no-feature-board");

    private async Task<FeatureBoardViewDto> FeatureViewAsync(NpgsqlConnection connection, NoFeatureArrangement work)
    {
        var key = await connection.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @Feature", work);
        return await Api.GetAsync<FeatureBoardViewDto>($"api/projects/{work.ProjectId}/work-items/by-key/{key}/feature-board");
    }

    private static List<CardDto> Tasks(TaskboardRowDto row) => [.. row.Cells.SelectMany(c => c.Tasks)];

    private static Task<HttpResponseMessage> PostMoveAsync(ApiClient api, NoFeatureArrangement work, TaskboardMoveRequest request)
        => api.PostWireAsync($"api/projects/{work.ProjectId}/no-feature-board/moves", request);

    private async Task<TaskboardMoveResultDto> MoveAsync(NoFeatureArrangement work, TaskboardMoveRequest request)
    {
        using var response = await PostMoveAsync(Api, work, request);
        return await response.ReadAsync<TaskboardMoveResultDto>();
    }

    private async Task<Guid> CreateAsync(NoFeatureArrangement work, WorkItemTypeId type, Guid? parentId)
    {
        using var response = await Api.PostWireAsync("api/work-items", new WorkItemCreate(work.ProjectId, type, $"Added {type}", parentId, null, null));
        return (await response.ReadAsync<WriteResult>()).Id;
    }

    private static Task<Guid> TaskStateAsync(NpgsqlConnection connection, NoFeatureArrangement work, string category)
        => connection.ExecuteScalarAsync<Guid>(
            "SELECT id FROM state WHERE project_id = @ProjectId AND type = 'task' AND category = @category AND archived_at IS NULL ORDER BY sort_order LIMIT 1",
            new { work.ProjectId, category });

    private static Task<Guid?> ParentOfAsync(NpgsqlConnection connection, Guid id)
        => connection.ExecuteScalarAsync<Guid?>("SELECT parent_id FROM work_item WHERE id = @id", new { id });

    private static Task<Guid?> SprintOfAsync(NpgsqlConnection connection, Guid id)
        => connection.ExecuteScalarAsync<Guid?>("SELECT sprint_id FROM work_item WHERE id = @id", new { id });

    private static Task<int> AddMemberAsync(NpgsqlConnection connection, NoFeatureArrangement work, Guid user)
        => connection.ExecuteAsync(
            "INSERT INTO project_member (id, project_id, user_id, role) VALUES (@id, @ProjectId, @user, 'member')",
            new { id = Guid.NewGuid(), work.ProjectId, user });
}
