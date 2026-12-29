using ShipLean.Contracts.Delays;

namespace ShipLean.Application.Features.Delays;

// TODO: replace the null answer with one list of questions for the sprint, asked of the person who closed it.
public sealed class DelayQuestions : IDelayQuestions
{
    public Task<DelayQuestionsAsked?> AskAsync(
        Guid projectId, Guid sprintId, Guid fallbackOwner, IReadOnlyList<FeatureDelay> unexplained, CancellationToken cancellationToken)
        => Task.FromResult<DelayQuestionsAsked?>(null);
}
