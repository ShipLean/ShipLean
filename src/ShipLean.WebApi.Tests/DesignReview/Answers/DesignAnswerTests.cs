using ShipLean.Contracts.Asks;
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
        var number = await RecordDecisionAsync("The first way", "The second way");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "recommended"))).ReadAsync<DesignAnswerDto>();

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.State, decision.AnswerKind).ShouldBe((DecisionState.Confirmed, AnswerKind.Recommended));
        (answer.RecordedAs, answer.Label, answer.Question, answer.Sent).ShouldBe((DesignAnswerRecord.Decision, "The first way", $"D{number}", false));
    }

    [Test]
    public async Task Answer_WhenRecommendedForASettledDecision_ShouldChangeItBackToRecommended()
    {
        var number = await RecordDecisionAsync("The first way", "The second way");
        await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:1"));

        await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "recommended"));

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.State, decision.AnswerKind).ShouldBe((DecisionState.Confirmed, AnswerKind.Recommended));
    }

    [Test]
    public async Task Answer_WhenAlternative1_ShouldChangeToTheFirstAlternative()
    {
        var number = await RecordDecisionAsync("The first way", "The second way", "The third way");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:2"))).ReadAsync<DesignAnswerDto>();

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.State, decision.AnswerKind, decision.AlternativeIndex, decision.CurrentAnswer).ShouldBe((DecisionState.Changed, AnswerKind.Alternative, 1, "The third way"));
        answer.Label.ShouldBe("The third way");
    }

    [Test]
    public async Task Answer_WhenTheFirstAlternative_ShouldChangeToIndexZero()
    {
        var number = await RecordDecisionAsync("The first way", "The second way", "The third way");

        await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:1"));

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.AlternativeIndex, decision.CurrentAnswer).ShouldBe((0, "The second way"));
    }

    [Test]
    public async Task Answer_WhenOwnWords_ShouldChangeToOwn()
    {
        var number = await RecordDecisionAsync("The first way", "The second way");

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "Neither: ship both behind a flag.", "Own words"))).ReadAsync<DesignAnswerDto>();

        var decision = (await AsksAsync()).Decisions.Single(d => d.Number == number);
        (decision.State, decision.AnswerKind, decision.CurrentAnswer).ShouldBe((DecisionState.Changed, AnswerKind.Own, "Neither: ship both behind a flag."));
        (answer.RecordedAs, answer.Label).ShouldBe((DesignAnswerRecord.Decision, "Neither: ship both behind a flag."));
    }

    [Test]
    public async Task Answer_WhenAnAlternativeThatDoesNotExist_ShouldBeRefusedAndStoreNothing()
    {
        var number = await RecordDecisionAsync("The first way", "The second way");

        using var response = await Api.PostJsonAsync(AnswersUrl, Request($"D{number}", "alternative:7"));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
        (await Api.GetAsync<DesignReviewDto>($"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={Design}")).Answers.ShouldNotContain(a => a.Question == $"D{number}");
    }

    [Test]
    public async Task Answer_WhenForAnOpenQuestion_ShouldAnswerIt()
    {
        var number = await AskQuestionAsync();

        var answer = await (await Api.PostJsonAsync(AnswersUrl, Request($"Q{number}", "Say what a design is.", "Own words"))).ReadAsync<DesignAnswerDto>();

        var question = (await AsksAsync()).Questions.Single(q => q.Number == number);
        (question.State, question.Answer?.Body).ShouldBe((QuestionState.Answered, "Say what a design is."));
        (answer.RecordedAs, answer.Label).ShouldBe((DesignAnswerRecord.Question, "Say what a design is."));
    }

    [Test]
    public async Task Answer_WhenForAQuestionWithOptionsAndTheValueIsNotOne_ShouldBeRefused()
    {
        var number = await AskQuestionAsync("Yes", "No");

        using var response = await Api.PostJsonAsync(AnswersUrl, Request($"Q{number}", "Maybe"));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
        (await AsksAsync()).Questions.Single(q => q.Number == number).State.ShouldBe(QuestionState.Open);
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
        var number = await RecordDecisionAsync("The first way", "The second way");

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
        var number = await RecordDecisionAsync("The first way");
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
    public async Task Answer_WhenTheValueIsBlank_ShouldBeRefused()
    {
        using var response = await Api.PostJsonAsync(AnswersUrl, Request(null, "   "));

        (await ApiClient.ReadApiErrorAsync(response, System.Net.HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
    }
}
