using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.DesignReview;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.DesignReview.Answers;

// SHIP-104's seeded design (review.html, forms D4, D5 and Q2) with its bytes in an in-memory blob store. A test records its own decisions and
// questions on the Feature (the page's forms don't have to name them to be confirmed), so one test never settles another's.
public abstract class DesignAnswerFixture : ApiFixture
{
    protected const string Design = "review.html";

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    protected static string AnswersUrl => $"api/work-items/{SeedIds.DesignReview.Feature}/design/answers";

    protected static DesignAnswerRequest Request(string? question, string value, string label = "Page label")
        => new(Design, SeedIds.DesignReview.Page, question, value, label);

    protected async Task<int> RecordDecisionAsync(string recommended = "Recommended text", params string[] alternatives)
    {
        var recorded = await Host.Services.GetRequiredService<IDecisionRecorder>()
            .RecordAsync(SeedIds.DesignReview.Feature, [new DecisionRecord(null, "Which one?", recommended, alternatives, null)]);
        return recorded.Created.Single();
    }

    protected async Task<int> AskQuestionAsync(params string[] options)
        => (await Host.Services.GetRequiredService<IQuestionWrites>().AskAsync(SeedIds.DesignReview.Feature, "What do you think?", options)).Number;

    protected Task<ItemAsksDto> AsksAsync() => Host.Services.GetRequiredService<IItemAsks>().GetAsync(SeedIds.DesignReview.Feature);
}
