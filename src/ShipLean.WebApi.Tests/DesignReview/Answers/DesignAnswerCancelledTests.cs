using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.DesignReview;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.DesignReview;
using ShipLean.TestSupport;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Answers;

// B2: once the ask write has gone through it cannot be rolled back, so a caller that goes away right then still gets the design_answer row and its event.
[TestFixture]
[NonParallelizable]
public class DesignAnswerCancelledTests : DesignAnswerFixture
{
    private static CancellationTokenSource? cancelAfterAsk;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        var original = services.Last(d => d.ServiceType == typeof(IQuestionWrites));
        services.Remove(original);
        services.Add(new ServiceDescriptor(typeof(IQuestionWrites), sp =>
            new CancellingQuestionWrites((IQuestionWrites)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!)), original.Lifetime));
    };

    [Test]
    public async Task Answer_WhenTheCallerGoesAwayAfterTheAskWrite_ShouldStillStoreTheAnswer()
    {
        var number = await AskQuestionAsync();
        var page = await NameAsync($"Q{number}");
        using var cancel = new CancellationTokenSource();
        cancelAfterAsk = cancel;
        try
        {
            using var scope = Host.Services.CreateScope();

            var answer = await scope.ServiceProvider.GetRequiredService<DesignAnswerCommands>()
                .ConfirmAsync(SeedIds.DesignReview.Feature, new DesignAnswerRequest(Design, page, $"Q{number}", "My answer", "x"), cancel.Token);

            answer.Question.ShouldBe($"Q{number}");
            (await AsksAsync()).Questions.Single(q => q.Number == number).Answer?.Body.ShouldBe("My answer");
            var stored = (await Api.GetAsync<DesignReviewDto>($"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={Design}")).Answers;
            stored.Count(a => a.Question == $"Q{number}").ShouldBe(1);
        }
        finally
        {
            cancelAfterAsk = null;
        }
    }

    private sealed class CancellingQuestionWrites(IQuestionWrites inner) : IQuestionWrites
    {
        public Task<AskedQuestion> AskAsync(Guid workItemId, string text, IReadOnlyList<string>? options = null, CancellationToken cancellationToken = default)
            => inner.AskAsync(workItemId, text, options, cancellationToken);

        public async Task<Guid> AnswerAsync(Guid workItemId, int number, string body, CancellationToken cancellationToken = default)
        {
            var id = await inner.AnswerAsync(workItemId, number, body, cancellationToken);
            if (cancelAfterAsk is { } source) { await source.CancelAsync(); }
            return id;
        }

        public Task WithdrawAsync(Guid workItemId, int number, CancellationToken cancellationToken = default)
            => inner.WithdrawAsync(workItemId, number, cancellationToken);
    }
}
