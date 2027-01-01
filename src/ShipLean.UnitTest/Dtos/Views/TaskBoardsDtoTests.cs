using ShipLean.Contracts.Taskboard;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems;
using ShipLean.UnitTest.Dtos.Boards;

namespace ShipLean.UnitTest.Dtos.Views;

// The Task boards list, the No Feature board and the replies to its moves.
[TestFixture]
public class TaskBoardsDtoTests
{
    [TestCase("task-boards.json")]
    [TestCase("task-boards-tokens.json")]
    public void TaskBoardsDto_WhenSerialised_ShouldMatchTheFixture(string file)
    {
        BoardDtoFixture.SurvivesRoundTrip<TaskBoardsDto>(BoardDtoFixture.Read("views", file)).ShouldBeTrue();
    }

    [Test]
    public void NoFeatureBoardViewDto_WhenSerialised_ShouldMatchTheFixture()
    {
        BoardDtoFixture.SurvivesRoundTrip<NoFeatureBoardViewDto>(BoardDtoFixture.Read("views", "no-feature-board-view.json")).ShouldBeTrue();
    }

    [Test]
    public void MoveOnNoFeatureBoard_WhenSerialised_ShouldMatchTheFixture()
    {
        BoardDtoFixture.SurvivesRoundTrip<TaskboardMoveResultDto>(BoardDtoFixture.Read("views", "no-feature-board-move-result.json")).ShouldBeTrue();
    }

    [Test]
    public void MoveOnNoFeatureBoard_WhenItConflicts_ShouldHaveTheConflictBody()
    {
        BoardDtoFixture.SurvivesRoundTrip<ConflictDto>(BoardDtoFixture.Read("views", "no-feature-board-move-conflict.json")).ShouldBeTrue();
    }
}
