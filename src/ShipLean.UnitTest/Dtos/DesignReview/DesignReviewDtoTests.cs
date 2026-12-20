using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Events;
using ShipLean.TestSupport;
using Shouldly;

namespace ShipLean.UnitTest.Dtos.DesignReview;

[TestFixture]
public class DesignReviewDtoTests
{
    private static readonly JsonSerializerOptions Options = ApiJson.CreateOptions();

    [Test]
    public void DesignReview_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-review.json");

        var value = fixture.Deserialize<DesignReviewDto>(Options)!;

        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
        value.Design.Name.Length.ShouldBeGreaterThan(100);
        value.Comments[0].Anchor.Quote.Length.ShouldBe(DesignReviewLimits.Quote);
    }

    [Test]
    public void DesignReview_WhenTheProjectHasNoAgent_ShouldWriteANullAgent()
    {
        var fixture = Fixture("design-review-no-agent.json");

        var value = fixture.Deserialize<DesignReviewDto>(Options)!;

        value.Agent.ShouldBeNull();
        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignAnchor_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-anchor.json");

        var whole = fixture["whole"].Deserialize<DesignAnchor>(Options)!;
        var range = fixture["range"].Deserialize<DesignAnchor>(Options)!;

        whole.TextStart.ShouldBeNull();
        range.TextEnd.ShouldBe(18);
        JsonNode.DeepEquals(fixture["whole"], JsonSerializer.SerializeToNode(whole, Options)).ShouldBeTrue();
        JsonNode.DeepEquals(fixture["range"], JsonSerializer.SerializeToNode(range, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignAsk_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-ask.json");

        var decision = fixture["decision"].Deserialize<DesignAskDto>(Options)!;
        var question = fixture["question"].Deserialize<DesignAskDto>(Options)!;

        (decision.Kind, question.Kind).ShouldBe((DesignAskKind.Decision, DesignAskKind.Question));
        JsonNode.DeepEquals(fixture["decision"], JsonSerializer.SerializeToNode(decision, Options)).ShouldBeTrue();
        JsonNode.DeepEquals(fixture["question"], JsonSerializer.SerializeToNode(question, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignAnswer_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-answer.json");

        var value = fixture.Deserialize<List<DesignAnswerDto>>(Options)!;

        value.Select(a => a.RecordedAs).ShouldBe([DesignAnswerRecord.Decision, DesignAnswerRecord.Question, DesignAnswerRecord.None]);
        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignComment_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-comment.json");

        var value = fixture.Deserialize<List<DesignCommentDto>>(Options)!;

        value[0].Resolved.ShouldBeNull();
        value[1].Resolved!.ByAgent.ShouldBeTrue();
        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignAgent_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-agent.json");

        var value = fixture.Deserialize<DesignAgentDto>(Options)!;

        value.State.ShouldBe(DesignSessionState.Waiting);
        value.Batches.Select(b => b.State).ShouldBe([DesignBatchState.Returned, DesignBatchState.Refused]);
        value.Batches.Select(b => (b.Answers, b.Comments)).ShouldBe([(1, 1), (1, 2)]);
        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignRequests_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-requests.json");

        var answer = fixture["answer"].Deserialize<DesignAnswerRequest>(Options)!;
        var answerNoQuestion = fixture["answerNoQuestion"].Deserialize<DesignAnswerRequest>(Options)!;
        var comment = fixture["comment"].Deserialize<DesignCommentRequest>(Options)!;
        var reply = fixture["reply"].Deserialize<DesignReplyRequest>(Options)!;
        var batch = fixture["batch"].Deserialize<DesignBatchRequest>(Options)!;
        var batchNoMessage = fixture["batchNoMessage"].Deserialize<DesignBatchRequest>(Options)!;
        var sessionEnd = fixture["sessionEnd"].Deserialize<DesignSessionEndRequest>(Options)!;
        var mark = fixture["mark"].Deserialize<DesignMarkRequest>(Options)!;

        answerNoQuestion.Question.ShouldBeNull();
        batchNoMessage.Message.ShouldBeNull();
        object[] values = [answer, answerNoQuestion, comment, reply, batch, batchNoMessage, sessionEnd, mark];
        string[] keys = ["answer", "answerNoQuestion", "comment", "reply", "batch", "batchNoMessage", "sessionEnd", "mark"];
        for (var i = 0; i < values.Length; i++)
        {
            JsonNode.DeepEquals(fixture[keys[i]], JsonSerializer.SerializeToNode(values[i], values[i].GetType(), Options)).ShouldBeTrue(keys[i]);
        }
    }

    [Test]
    public void DesignAgentReply_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-agent-reply.json");

        var value = fixture.Deserialize<DesignAgentReply>(Options)!;

        value.Replies.Select(r => r.Changed).ShouldBe([true, false]);
        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignStates_WhenRoundTripped_ShouldMatchTheFixtures()
    {
        var session = Fixture("design-session-states.json");
        var batch = Fixture("design-batch-states.json");

        var sessionValue = session.Deserialize<List<DesignSessionState>>(Options)!;
        var batchValue = batch.Deserialize<List<DesignBatchState>>(Options)!;

        sessionValue.ShouldBe(Enum.GetValues<DesignSessionState>());
        batchValue.ShouldBe(Enum.GetValues<DesignBatchState>());
        JsonNode.DeepEquals(session, JsonSerializer.SerializeToNode(sessionValue, Options)).ShouldBeTrue();
        JsonNode.DeepEquals(batch, JsonSerializer.SerializeToNode(batchValue, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignReviewLimits_WhenRead_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-limits.json");

        var actual = new JsonObject
        {
            ["selector"] = DesignReviewLimits.Selector,
            ["name"] = DesignReviewLimits.Name,
            ["quote"] = DesignReviewLimits.Quote,
            ["snippet"] = DesignReviewLimits.Snippet,
            ["commentBody"] = DesignReviewLimits.CommentBody,
            ["batchMessage"] = DesignReviewLimits.BatchMessage,
            ["batchItems"] = DesignReviewLimits.BatchItems,
            ["choiceValue"] = DesignReviewLimits.ChoiceValue,
            ["choiceLabel"] = DesignReviewLimits.ChoiceLabel,
            ["choiceQuestion"] = DesignReviewLimits.ChoiceQuestion,
        };

        JsonNode.DeepEquals(fixture, actual).ShouldBeTrue();
    }

    [Test]
    public void DesignSessionRecords_WhenCreated_ShouldKeepTheirValues()
    {
        var id = Guid.NewGuid();

        var live = new DesignSessionLive(id, "inputRequired");
        var sent = new DesignSessionSent(id, true);

        (live.SessionId, live.State, sent.SessionId, sent.Started).ShouldBe((id, "inputRequired", id, true));
    }

    [Test]
    public void AgentSessionMode_WhenListed_ShouldHaveEveryModeInOrderAndDesignOnTheWireAsDesign()
    {
        var wire = JsonSerializer.Serialize(AgentSessionMode.Design, Options);

        wire.ShouldBe("\"design\"");
        Enum.GetValues<AgentSessionMode>().ShouldBe([AgentSessionMode.Implement, AgentSessionMode.Propose, AgentSessionMode.Demo, AgentSessionMode.Design, AgentSessionMode.Ritual]);
    }

    [Test]
    public void DesignReviewChange_WhenSerialised_ShouldPinAllFourWireNames()
    {
        var fixture = Fixture("design-review-changes.json");

        var actual = Enum.GetValues<DesignReviewChange>().Select(change => JsonSerializer.SerializeToNode(change, Options)).ToArray();

        JsonNode.DeepEquals(fixture, new JsonArray(actual)).ShouldBeTrue();
        Enum.GetValues<DesignReviewChange>().Length.ShouldBe(4);
    }

    [Test]
    public void AgentSessionModes_WhenDesign_ShouldWriteDesignOnTheWire()
    {
        AgentSessionModes.ToWire(AgentSessionMode.Design).ShouldBe("design");
        AgentSessionModes.Design.ShouldBe("design");
    }

    [Test]
    public void DesignReviewChanged_WhenSerialised_ShouldMatchTheEventsFixture()
    {
        var expected = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "events", "events.json")))!["designReviewChanged"]!;
        var projectId = Guid.Parse("00000002-0000-4000-8000-000000000001");
        var itemId = Guid.Parse("00000005-0000-4000-8001-000000000104");

        var actual = JsonSerializer.SerializeToNode<ProjectEvent>(
            new DesignReviewChanged(projectId, itemId, "review.html", DesignReviewChange.Version, 3) { ClientId = "tab-7f3a91c2" }, Options);

        JsonNode.DeepEquals(expected, actual).ShouldBeTrue();
    }

    private static JsonNode Fixture(string file)
        => JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "designReview", file)))!;
}
