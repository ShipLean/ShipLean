using ShipLean.Application.Features.Delays;
using ShipLean.Contracts.Delays;

namespace ShipLean.UnitTest.Delays;

[TestFixture]
public class DelayQuestionTextTests
{
    private static FeatureDelayWait Wait(string label, string? pullRequestUrl, params string[] itemKeys)
        => new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, 0, label, pullRequestUrl, itemKeys);

    private static FeatureDelay Delay(FeatureDelayKind kind, string title, params FeatureDelayWait[] waits)
        => new(Guid.NewGuid(), "SHIP-12", title, kind, 10.7, "10.7 h", 0.43, waits);

    [Test]
    public void Text_WhenWaitsHavePullRequests_ShouldNameTheLongestThree()
    {
        var delay = Delay(
            FeatureDelayKind.WaitingForMerge, "Payments",
            Wait("6.1 h", "https://example.com/acme/shop/pull/154"), Wait("4.6 h", "https://example.com/acme/shop/pull/153/"),
            Wait("2 h", "https://example.com/acme/shop/pull/152"), Wait("1 h", "https://example.com/acme/shop/pull/151"));

        DelayQuestionText.For(delay).ShouldBe(
            "SHIP-12, waiting for merge: Payments waited 10.7 h for merge, 43% of its build time. The longest waits were pull request 154 (6.1 h), pull request 153 (4.6 h) and pull request 152 (2 h). Why?");
    }

    [Test]
    public void Text_WhenAWaitHasNoPullRequest_ShouldNameTheTasks()
    {
        var delay = Delay(FeatureDelayKind.BetweenTasks, "Payments", Wait("6.1 h", null, "SHIP-13", "SHIP-14"), Wait("4.6 h", null, "SHIP-15"));

        DelayQuestionText.For(delay).ShouldBe(
            "SHIP-12, between tasks: Payments waited 10.7 h between tasks, 43% of its build time. The longest waits were tasks SHIP-13 and SHIP-14 (6.1 h) and task SHIP-15 (4.6 h). Why?");
    }

    [Test]
    public void Text_WhenBlocked_ShouldSaySo()
    {
        var delay = Delay(FeatureDelayKind.Blocked, "Payments", Wait("10.7 h", null, "SHIP-13"));

        DelayQuestionText.For(delay).ShouldBe(
            "SHIP-12, blocked: Payments was blocked for 10.7 h, 43% of its build time. The longest wait was task SHIP-13 (10.7 h). Why?");
    }

    [Test]
    public void Text_WhenTheTitleIsVeryLong_ShouldCutIt()
    {
        var delay = Delay(FeatureDelayKind.Blocked, new string('a', 3000), Wait("10.7 h", null, "SHIP-13"));

        DelayQuestionText.For(delay).ShouldContain($": {new string('a', 200)}… was blocked");
    }
}
