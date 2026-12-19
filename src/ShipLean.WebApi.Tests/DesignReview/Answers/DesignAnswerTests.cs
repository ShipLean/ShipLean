using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Sprints.Api;
using Microsoft.Extensions.DependencyInjection;

namespace ShipLean.WebApi.Tests.DesignReview.Answers;

// POST api/work-items/{id}/design/answers on SHIP-104's seeded design.
[TestFixture]
[NonParallelizable]
public class DesignAnswerTests : DesignAnswerFixture
{
    [Test]
    public async Task Answer_WhenRecommendedForAnOpenDecision_ShouldConfirmIt()
    {
        var number = await RecordNamedDecisionAsync("The first way", "The second way");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "recommended"))).ReadAsync<DesignAnswerDto>();

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.State, decision.AnswerKind).ShouldBe((DecisionState.Confirmed, AnswerKind.Recommended));
        (answer.RecordedAs, answer.Label, answer.Question, answer.Sent).ShouldBe((DesignAnswerRecord.Decision, "The first way", $"D{number}", false));
    }

    [Test]
    public async Task Answer_WhenTheDecisionIsSettled_ShouldBeRefusedAndStoreNothing([Values("recommended", "alternative:1", "Own words instead")] string value)
    {
        var number = await RecordNamedDecisionAsync("The first way", "The second way");
        await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "recommended"));
        var before = (await AsksAsync()).Decisions.Single(d => d.Number == number);

        using var response = await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", value));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
        var after = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (after.State, after.AnswerKind, after.CurrentAnswer).ShouldBe((before.State, before.AnswerKind, before.CurrentAnswer));
        (await Stored()).Count(a => a.Question == $"D{number}").ShouldBe(1);
    }

    [Test]
    public async Task Answer_WhenTheQuestionIsAnswered_ShouldBeRefusedAndStoreNothing()
    {
        var number = await AskNamedQuestionAsync();
        await Api.PostJsonAsync(AnswersUrl, Request($"Q{number}", "First answer"));

        using var response = await Api.PostJsonAsync(AnswersUrl, Request($"Q{number}", "Second answer"));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
        (await AsksAsync()).Questions.Single(q => q.Number == number).Answer?.Body.ShouldBe("First answer");
        (await Stored()).Count(a => a.Question == $"Q{number}").ShouldBe(1);
    }

    [Test]
    public async Task Answer_WhenTheRefIsOnTheFeatureButNotInTheDesign_ShouldRecordNoneAndLeaveTheAskAlone()
    {
        var number = await RecordDecisionAsync("The first way", "The second way");
        await NameAsync();

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:1", "Recommended"))).ReadAsync<DesignAnswerDto>();

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        decision.State.ShouldBe(DecisionState.Open);
        (answer.RecordedAs, answer.Label, answer.Sent).ShouldBe((DesignAnswerRecord.None, "Recommended", false));
    }

    [Test]
    public async Task Answer_WhenTheRefIsSpelledLoosely_ShouldStoreTheAsksOwnRef()
    {
        var number = await RecordNamedDecisionAsync("The first way");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"d0{number}", "Recommended"))).ReadAsync<DesignAnswerDto>();

        (answer.Question, answer.RecordedAs, answer.Label).ShouldBe(($"D{number}", DesignAnswerRecord.Decision, "The first way"));
        (await AsksAsync()).Decisions.Single(d => d.Number == number).State.ShouldBe(DecisionState.Confirmed);
    }

    [Test]
    public async Task Answer_WhenAWithdrawnDecision_ShouldRecordNone()
    {
        var number = await RecordNamedDecisionAsync("The first way");
        await WithdrawDecisionAsync(number);

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "recommended"))).ReadAsync<DesignAnswerDto>();

        answer.RecordedAs.ShouldBe(DesignAnswerRecord.None);
    }

    private async Task<IReadOnlyList<DesignAnswerDto>> Stored()
        => (await Api.GetAsync<DesignReviewDto>($"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={Design}")).Answers;

    private async Task<int> RecordNamedDecisionAsync(string recommended, params string[] alternatives)
    {
        var number = await RecordDecisionAsync(recommended, alternatives);
        await NameAsync($"D{number}");
        return number;
    }

    private async Task<int> AskNamedQuestionAsync(params string[] options)
    {
        var number = await AskQuestionAsync(options);
        await NameAsync($"Q{number}");
        return number;
    }

    [Test]
    public async Task Answer_WhenAlternative1_ShouldChangeToTheFirstAlternative()
    {
        var number = await RecordNamedDecisionAsync("The first way", "The second way", "The third way");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:2"))).ReadAsync<DesignAnswerDto>();

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.State, decision.AnswerKind, decision.AlternativeIndex, decision.CurrentAnswer).ShouldBe((DecisionState.Changed, AnswerKind.Alternative, 1, "The third way"));
        answer.Label.ShouldBe("The third way");
    }

    [Test]
    public async Task Answer_WhenTheFirstAlternative_ShouldChangeToIndexZero()
    {
        var number = await RecordNamedDecisionAsync("The first way", "The second way", "The third way");

        await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:1"));

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.AlternativeIndex, decision.CurrentAnswer).ShouldBe((0, "The second way"));
    }

    [Test]
    public async Task Answer_WhenOwnWords_ShouldChangeToOwn()
    {
        var number = await RecordNamedDecisionAsync("The first way", "The second way");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "Neither: ship both behind a flag.", "Own words"))).ReadAsync<DesignAnswerDto>();

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.State, decision.AnswerKind, decision.CurrentAnswer).ShouldBe((DecisionState.Changed, AnswerKind.Own, "Neither: ship both behind a flag."));
        (answer.RecordedAs, answer.Label).ShouldBe((DesignAnswerRecord.Decision, "Neither: ship both behind a flag."));
    }

    [Test]
    public async Task Answer_WhenAnAlternativeThatDoesNotExist_ShouldBeRefusedAndStoreNothing()
    {
        var number = await RecordNamedDecisionAsync("The first way", "The second way");

        using var response = await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:7"));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
        (await Api.GetAsync<DesignReviewDto>($"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={Design}")).Answers.ShouldNotContain(a => a.Question == $"D{number}");
    }

    [Test]
    public async Task Answer_WhenForAQuestion_ShouldAnswerIt()
    {
        var number = await AskNamedQuestionAsync();

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"Q{number}", "Say what a design is.", "Own words"))).ReadAsync<DesignAnswerDto>();

        var question = (await AsksAsync()).Questions.Single(q => q.Number == number);
        (question.State, question.Answer?.Body).ShouldBe((QuestionState.Answered, "Say what a design is."));
        (answer.RecordedAs, answer.Label).ShouldBe((DesignAnswerRecord.Question, "Say what a design is."));
    }

    [Test]
    public async Task Answer_WhenForAQuestionWithOptionsAndTheValueIsNotOne_ShouldTakeItAsOwnWords()
    {
        var number = await AskNamedQuestionAsync("Yes", "No");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"Q{number}", "Yes, but ask Ana first", "Yes"))).ReadAsync<DesignAnswerDto>();

        (await AsksAsync()).Questions.Single(q => q.Number == number).Answer?.Body.ShouldBe("Yes, but ask Ana first");
        (answer.RecordedAs, answer.Label).ShouldBe((DesignAnswerRecord.Question, "Yes, but ask Ana first"));
    }

    [Test]
    public async Task Answer_WhenNamingNothing_ShouldBeRecordedForTheNextBatch()
    {
        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request("size-picker", "large", "Large"))).ReadAsync<DesignAnswerDto>();
        var unnamed = await (await Api.PostJsonAsync(AnswersUrl, Request(null, "small", "Small"))).ReadAsync<DesignAnswerDto>();

        (answer.RecordedAs, answer.Sent, answer.Question).ShouldBe((DesignAnswerRecord.None, false, "size-picker"));
        (unnamed.RecordedAs, unnamed.Sent, unnamed.Question).ShouldBe((DesignAnswerRecord.None, false, null));
    }

    [Test]
    public async Task Answer_WhenTheRefIsAMissingNumber_ShouldBeRecordedAsNone()
    {
        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request("D9999", "recommended", "Option"))).ReadAsync<DesignAnswerDto>();

        answer.RecordedAs.ShouldBe(DesignAnswerRecord.None);
    }

    [Test]
    public async Task Answer_WhenTheLabelDisagreesWithTheValue_ShouldStoreTheOptionsOwnText()
    {
        var number = await RecordNamedDecisionAsync("The first way", "The second way");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:1", "Recommended"))).ReadAsync<DesignAnswerDto>();

        var listed = (await Api.GetAsync<DesignReviewDto>($"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={Design}")).Answers.Single(a => a.Id == answer.Id);
        (answer.Label, listed.Label).ShouldBe(("The second way", "The second way"));
    }

    [Test]
    public async Task Answer_ShouldRaiseAnswersChanged()
    {
        using var watch = new ProjectEventWatch(Host.Services.GetRequiredService<IProjectEvents>(), SeedIds.Projects.Ship);

        await Api.PostJsonAsync(AnswersUrl, Request(null, "large"));

        var changed = await watch.NextAsync<DesignReviewChanged>(e => e.Change == DesignReviewChange.Answers);
        (changed.WorkItemId, changed.DesignName).ShouldBe((SeedIds.DesignReview.Feature, Design));
    }

    [Test]
    public async Task Answer_ShouldTrackAnswerConfirmedWithRecorded()
    {
        var number = await RecordNamedDecisionAsync("The first way");
        var usage = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

        await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "recommended"));

        var tracked = usage.Events.Last(e => e.Name == UsageEventNames.DesignReviewAnswerConfirmed);
        tracked.Properties[UsageProps.Recorded].ShouldBe("decision");
    }

    [Test]
    public async Task Answer_WhenTheVersionIsOfAnotherDesign_ShouldBeRefused()
    {
        using var response = await Api.PostJsonAsync(AnswersUrl, new DesignAnswerRequest("other.html", SeedIds.DesignReview.Page, null, "x", "x"));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
    }

    [Test]
    public async Task Answer_WhenTheVersionIsNotMarkedAsADesign_ShouldBeNotADesign()
    {
        Guid plain;
        using (var scope = Host.Services.CreateScope())
        {
            plain = (await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().AddAsync(
                SeedIds.DesignReview.Feature, "plain.html", "text/html", new MemoryStream("<p>x</p>"u8.ToArray(), writable: false), design: false)).Id;
        }

        using var response = await Api.PostJsonAsync(AnswersUrl, new DesignAnswerRequest("plain.html", plain, null, "x", "x"));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.NotADesign);
    }

    [Test]
    public async Task Answer_WhenTheAttachmentIsOfAnotherItem_ShouldBeNotFound()
    {
        Guid elsewhere;
        using (var scope = Host.Services.CreateScope())
        {
            elsewhere = (await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().AddAsync(
                SeedIds.WorkItems.Ship89, Design, "text/html", new MemoryStream("<p>x</p>"u8.ToArray(), writable: false), design: false)).Id;
        }

        using var response = await Api.PostJsonAsync(AnswersUrl, new DesignAnswerRequest(Design, elsewhere, null, "x", "x"));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Answer_WhenTheValueIsBlank_ShouldBeRefused()
    {
        using var response = await Api.PostJsonAsync(AnswersUrl, Request(null, "   "));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
    }
}
