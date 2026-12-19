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
        using var scope = Host.Services.CreateScope();
        var recorded = await scope.ServiceProvider.GetRequiredService<IDecisionRecorder>()
            .RecordAsync(SeedIds.DesignReview.Feature, [new DecisionRecord(null, "Which one?", recommended, alternatives, null)]);
        return recorded.Created.Single();
    }

    protected async Task<int> AskQuestionAsync(params string[] options)
    {
        using var scope = Host.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IQuestionWrites>().AskAsync(SeedIds.DesignReview.Feature, "What do you think?", options)).Number;
    }

    protected async Task<ItemAsksDto> AsksAsync()
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IItemAsks>().GetAsync(SeedIds.DesignReview.Feature);
    }
}
