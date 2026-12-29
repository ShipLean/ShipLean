namespace ShipLean.Contracts.Delays;

// Asks about the delays nobody could explain, in one list for the sprint.
public interface IDelayQuestions
{
    // Null when nothing was asked: an empty list asks nothing.
    Task<DelayQuestionsAsked?> AskAsync(
        Guid projectId, Guid sprintId, Guid fallbackOwner, IReadOnlyList<FeatureDelay> unexplained, CancellationToken cancellationToken);
}
