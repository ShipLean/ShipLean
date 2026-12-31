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
    public async Task NoFeatureArrangement_WhenInserted_ShouldHoldEachCaseWithoutAFeature()
    {
        await using var connection = await OpenDatabaseAsync();

        // A Removed parent counts as no parent.
        var parentless = await connection.QueryAsync<string>(
            """
            SELECT w.type || ':' || s.category || CASE WHEN s.is_intake THEN ':intake' ELSE '' END FROM work_item w JOIN state s ON s.id = w.state_id
            LEFT JOIN work_item parent ON parent.id = w.parent_id LEFT JOIN state ps ON ps.id = parent.state_id
            WHERE w.project_id = @ProjectId AND w.type <> 'feature' AND (w.parent_id IS NULL OR ps.category = 'removed')
            """,
            new { _work.ProjectId });

        parentless.ShouldBe(
            [
                "story:inProgress", "bug:completed", "bug:resolved", "story:proposed", "task:proposed", "task:proposed",
                "story:removed", "action:proposed",
                // Under the Removed Feature under a live one; then the two in Triage.
                "story:proposed", "story:proposed:intake", "bug:proposed:intake",
            ],
            ignoreOrder: true);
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
        await using var connection = await OpenDatabaseAsync();
        var column = await connection.ExecuteScalarAsync<Guid>(
            "SELECT state_id FROM work_item WHERE id = @LooseTask", _work);
        var move = new TaskboardMoveRequest(_work.LooseTask, 1, column, null, null);
        using var member = await Api.PostJsonAsync(url, move);
        member.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var stranger = await Api.ActingAs(TestUser.Priya).PostJsonAsync(url, move);

        (await ApiClient.ReadApiErrorAsync(stranger, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
