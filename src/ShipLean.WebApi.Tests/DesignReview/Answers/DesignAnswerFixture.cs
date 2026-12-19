using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.DesignReview;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.DesignReview.Answers;

// SHIP-104's Feature with the seeded design's bytes in an in-memory blob store (the review page needs them). A test records its own decisions and questions
// on the Feature, then uploads a new version of answers.html whose forms name them (NameAsync): only an ask the live design names is answered, as the panel shows it.
public abstract class DesignAnswerFixture : ApiFixture
{
    protected const string Design = "answers.html";

    private Guid page;

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    [OneTimeSetUp]
    public async Task PutAnswersDesign()
    {
        ActAsSignedInUser();
        await NameAsync();
    }

    protected static string AnswersUrl => $"api/work-items/{SeedIds.DesignReview.Feature}/design/answers";

    protected DesignAnswerRequest Request(string? question, string value, string label = "Page label")
        => new(Design, page, question, value, label);

    // A new live version of answers.html whose forms name exactly these refs.
    protected async Task<Guid> NameAsync(params string[] refs) => page = await AddDesignAsync(Design, refs);

    protected async Task<Guid> AddDesignAsync(string name, params string[] refs)
    {
        var html = "<html><body>" + string.Concat(refs.Select(r => $"<form data-lavish-question=\"{r}\"></form>")) + "</body></html>";
        using var scope = Host.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().AddAsync(
            SeedIds.DesignReview.Feature, name, "text/html", new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html)), design: true)).Id;
    }

    protected async Task WithdrawDecisionAsync(int number)
    {
        using var scope = Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IDecisionAnswers>().AnswerAsync(
            SeedIds.DesignReview.Feature, new DecisionAnswer(number, DecisionAnswerAction.Withdraw, null, null, null, null));
    }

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
