using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Lanes.DesignReview;

// choices.js in the served review frame, at the C2 seam: the frame is opened top-level, so the page is its own parent and the `choice` messages it
// sends come back to a listener installed before any page script runs. The panel (lane B3) is not involved.
[TestFixture]
public class ChoiceFormTests : DesignReviewSeededTest
{
    private const string DesignName = "choices.html";

    private const string Listener = "window.__choices = []; window.__marker = 'same page'; window.addEventListener('message', e => { if (e.data && e.data.sl === 1 && e.data.type === 'choice') window.__choices.push(e.data); });";

    private const string Html = """
        <!doctype html><html><body>
        <form data-testid="plain" data-lavish-question="D4">
          <label><input type="radio" name="D4" value="recommended" data-testid="plain-a"> A. A card on Recordings</label>
          <label><input type="radio" name="D4" value="alternative:1" data-testid="plain-b"> B. Only in Settings</label>
          <button type="submit" data-testid="plain-submit">Queue answer D4</button>
        </form>
        <form data-testid="scripted" data-lavish-question="D5" onsubmit="window.lavish.queuePrompt('D5: Welcome', { text: 'Welcome', data: { question: 'D5', answer: 'recommended' } })">
          <label><input type="radio" name="D5" value="recommended" checked> Welcome</label>
          <button type="submit" data-testid="scripted-submit">Queue answer D5</button>
        </form>
        <form data-testid="elsewhere" data-lavish-question="Q2" action="https://example.invalid/post" method="post">
          <input type="text" name="t" value="Only the owner" data-testid="elsewhere-text">
          <button type="submit" data-testid="elsewhere-submit">Use this answer</button>
        </form>
        </body></html>
        """;

    // The acceptance host starts with no test user: registering ActingCurrentUser lets Host.ActAs write the attachment as Joel.
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<ActingCurrentUser>(sp => new ActingCurrentUser(sp, new CurrentUser(sp.GetRequiredService<ICurrentRequest>())));
        services.AddSingleton<ICurrentUser>(sp => sp.GetRequiredService<ActingCurrentUser>());
    };

    [OneTimeSetUp]
    public async Task AddTestDesign()
    {
        Host.ActAs(SeedIds.Users.Joel);
        using var scope = Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAttachmentStore>()
            .AddAsync(SeedIds.WorkItems.Ship104, DesignName, "text/html", new MemoryStream(Encoding.UTF8.GetBytes(Html)), design: true);
    }

    [Test]
    public async Task ChoiceForm_WhenSubmitted_ShouldSendOneChoiceAndPostNothing()
    {
        await OpenFrameAsync();
        await Page.GetByTestId("plain-b").CheckAsync();

        await Page.GetByTestId("plain-submit").ClickAsync();

        await Page.WaitForFunctionAsync("() => window.__choices.length > 0");
        var sent = await Page.EvaluateAsync<JsonElement[]>("() => window.__choices");
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("D4");
        sent[0].GetProperty("value").GetString().ShouldBe("alternative:1");
        sent[0].GetProperty("label").GetString().ShouldBe("B. Only in Settings");
        (await Page.EvaluateAsync<string>("() => window.__marker")).ShouldBe("same page");
    }

    [Test]
    public async Task ChoiceForm_WhenItsOwnScriptCallsQueuePrompt_ShouldStillSendOneChoice()
    {
        await OpenFrameAsync();

        await Page.GetByTestId("scripted-submit").ClickAsync();

        await Page.WaitForFunctionAsync("() => window.__choices.length > 0");
        var sent = await Page.EvaluateAsync<JsonElement[]>("() => window.__choices");
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("D5");
        sent[0].GetProperty("label").GetString().ShouldBe("Welcome");
    }

    [Test]
    public async Task ChoiceForm_WhenARadioChanges_ShouldSendNothing()
    {
        await OpenFrameAsync();

        await Page.GetByTestId("plain-a").CheckAsync();
        await Page.GetByTestId("plain-b").CheckAsync();
        // A later message proves the earlier ones had time to arrive: the listener sees them in order.
        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'choice', marker: true }, '*')");
        await Page.WaitForFunctionAsync("() => window.__choices.length > 0");

        var sent = await Page.EvaluateAsync<JsonElement[]>("() => window.__choices");
        sent.Length.ShouldBe(1);
        sent[0].TryGetProperty("marker", out _).ShouldBeTrue();
    }

    [Test]
    public async Task ChoiceForm_WhenItsActionPointsElsewhere_ShouldNotNavigate()
    {
        await OpenFrameAsync();
        var url = Page.Url;

        await Page.GetByTestId("elsewhere-submit").ClickAsync();

        await Page.WaitForFunctionAsync("() => window.__choices.length > 0");
        var sent = await Page.EvaluateAsync<JsonElement[]>("() => window.__choices");
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("Q2");
        sent[0].GetProperty("value").GetString().ShouldBe("Only the owner");
        Page.Url.ShouldBe(url);
        (await Page.EvaluateAsync<string>("() => window.__marker")).ShouldBe("same page");
    }

    [Test]
    public async Task QueuePrompt_WhenCalled_ShouldSendTheQuestionAndAnswer()
    {
        await OpenFrameAsync();

        await Page.EvaluateAsync("() => window.lavish.queuePrompt('Q2: Admin', { text: 'Admin', data: { question: 'Q2', answer: 'Admin' } })");

        await Page.WaitForFunctionAsync("() => window.__choices.length > 0");
        var sent = await Page.EvaluateAsync<JsonElement[]>("() => window.__choices");
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("Q2");
        sent[0].GetProperty("value").GetString().ShouldBe("Admin");
        sent[0].GetProperty("label").GetString().ShouldBe("Admin");
    }

    private async Task OpenFrameAsync()
    {
        var minted = await Page.APIRequest.PostAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104/frame?name={DesignName}&reopen=true",
            new APIRequestContextOptions { Headers = new Dictionary<string, string> { ["X-ShipLean-Client"] = "design-review-choice-test" } });
        minted.Ok.ShouldBeTrue(await minted.TextAsync());
        var baseUrl = JsonDocument.Parse(await minted.TextAsync()).RootElement.GetProperty("baseUrl").GetString();
        await Page.AddInitScriptAsync(Listener);
        await Page.GotoAsync(baseUrl + DesignName);
        await Page.GetByTestId("plain").WaitForAsync();
    }
}
