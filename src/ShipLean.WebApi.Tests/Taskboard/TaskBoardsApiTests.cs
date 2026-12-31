using System.Net;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Taskboard;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Taskboard;

// The Task boards list, the No Feature board and its moves: who may call them.
[TestFixture]
public class TaskBoardsApiTests : ApiFixture
{
    private NoFeatureArrangement _work = null!;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _work = await NoFeatureArrangement.InsertAsync(Api, connection, "NOFE");
    }

    [Test]
    public async Task NoFeatureArrangement_WhenInserted_ShouldHoldOneOfEachCaseWithoutAFeature()
    {
        await using var connection = await OpenDatabaseAsync();

        var parentless = await connection.QueryAsync<string>(
            """
            SELECT w.type || ':' || s.category FROM work_item w JOIN state s ON s.id = w.state_id
            WHERE w.project_id = @ProjectId AND w.parent_id IS NULL AND w.type <> 'feature'
            """,
            new { _work.ProjectId });

        parentless.ShouldBe(["story:inProgress", "bug:completed", "task:proposed", "story:removed", "action:proposed"], ignoreOrder: true);
    }

    [Test]
    public async Task TaskBoards_WhenNotAMember_ShouldBeNotFound()
    {
        var url = $"api/projects/{_work.ProjectId}/task-boards";
        using var member = await Api.GetAsync(url);
        member.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var stranger = await Api.ActingAs(TestUser.Priya).GetAsync(url);

        (await ApiClient.ReadApiErrorAsync(stranger, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task NoFeatureBoard_WhenNotAMember_ShouldBeNotFound()
    {
        var url = $"api/projects/{_work.ProjectId}/no-feature-board";
        using var member = await Api.GetAsync(url);
        member.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var stranger = await Api.ActingAs(TestUser.Priya).GetAsync(url);

        (await ApiClient.ReadApiErrorAsync(stranger, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task MoveOnNoFeatureBoard_WhenNotAMember_ShouldBeNotFound()
    {
        var url = $"api/projects/{_work.ProjectId}/no-feature-board/moves";
        var move = new TaskboardMoveRequest(_work.LooseTask, 1, Guid.NewGuid(), null, null);
        using var member = await Api.PostJsonAsync(url, move);
        member.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var stranger = await Api.ActingAs(TestUser.Priya).PostJsonAsync(url, move);

        (await ApiClient.ReadApiErrorAsync(stranger, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
