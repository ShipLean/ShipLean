using ShipLean.Application.Features.Timeline.Build;
using ShipLean.Application.Features.Timeline.Delays;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport.Timeline;

namespace ShipLean.UnitTest.Delays;

// The delays from the facts, through the same walk the timeline's split uses.
[TestFixture]
public class FeatureDelayBuilderTests
{
    private const string PullRequest = "https://github.com/acme/shop/pull/";

    private static readonly DateTimeOffset T0 = TimelineFactsBuilder.Start;
    private static readonly DateTimeOffset AsOf = T0.AddDays(30);

    private static TimelineFactsBuilder Facts(params string[] tasks)
    {
        var facts = new TimelineFactsBuilder().WithStory("SHIP-1");
        foreach (var task in tasks)
        {
            facts.WithTask(task, "SHIP-1");
        }

        return facts;
    }

    private static void Worked(TimelineFactsBuilder facts, string key, double fromHours, double toHours)
        => facts.WithMove(key, T0.AddHours(fromHours), "Active", StateCategory.InProgress)
            .WithMove(key, T0.AddHours(toHours), "Resolved", StateCategory.Resolved);

    private static void Done(TimelineFactsBuilder facts, double atHours)
        => facts.WithFeatureState("Done", StateCategory.Completed).WithMove("SHIP-99", T0.AddHours(atHours), "Done", StateCategory.Completed);

    private static void Blocked(TimelineFactsBuilder facts, string key, double fromHours, double toHours)
        => facts.WithBlockedTag(key, T0.AddHours(fromHours), true).WithBlockedTag(key, T0.AddHours(toHours), false);

    private static FeatureDelays Build(TimelineFactsBuilder builder, DateTimeOffset? asOf = null)
    {
        var facts = builder.Build();
        return FeatureDelayBuilder.Build(facts.Feature, TimelineBars.Execution(facts, asOf ?? AsOf));
    }

    [Test]
    public void Build_WhenTwoMergeWaitsAddUpToAQuarter_ShouldMakeOneDelayWithBothPullRequests()
    {
        var facts = Facts("SHIP-2", "SHIP-3", "SHIP-4");
        Worked(facts, "SHIP-2", 0, 5);
        facts.WithMerge(T0.AddHours(9.6), PullRequest + "1", "SHIP-2");
        Worked(facts, "SHIP-3", 9.6, 14);
        facts.WithMerge(T0.AddHours(20.1), PullRequest + "2", "SHIP-3");
        Worked(facts, "SHIP-4", 20.1, 25);
        Done(facts, 25);

        var delays = Build(facts);

        delays.BuildHours.ShouldBe(25);
        delays.WaitingHours.ShouldBe(10.7);
        var delay = delays.Delays.ShouldHaveSingleItem();
        (delay.Kind, delay.Hours, delay.Label, delay.ShareOfBuild).ShouldBe((FeatureDelayKind.WaitingForMerge, 10.7, "10.7 h", 0.43));
        (delay.FeatureKey, delay.FeatureTitle).ShouldBe(("SHIP-99", "Coupons v2"));
        delay.Waits.Select(wait => (wait.PullRequestUrl, wait.Hours, wait.Label))
            .ShouldBe([(PullRequest + "2", 6.1, "6.1 h"), (PullRequest + "1", 4.6, "4.6 h")]);
        delay.Waits[0].ItemKeys.ShouldBe(["SHIP-3"]);
    }

    [Test]
    public void Build_WhenKindsAreSmallApartButBigTogether_ShouldMakeNoDelay()
    {
        var facts = Facts("SHIP-2", "SHIP-3", "SHIP-4");
        Worked(facts, "SHIP-2", 0, 5);
        facts.WithMerge(T0.AddHours(8), PullRequest + "1", "SHIP-2");
        Worked(facts, "SHIP-3", 8, 12);
        Worked(facts, "SHIP-4", 15, 20);
        Done(facts, 20);

        var delays = Build(facts);

        delays.WaitingHours.ShouldBe(6);
        delays.Delays.ShouldBeEmpty();
    }

    [Test]
    public void Build_WhenAWaitOnlyRoundsUpToTwoHours_ShouldMakeNoDelay()
    {
        var facts = Facts("SHIP-2", "SHIP-3");
        Worked(facts, "SHIP-2", 0, 2);
        Worked(facts, "SHIP-3", 3.96, 6);
        Done(facts, 6);

        var delays = Build(facts);

        delays.WaitingHours.ShouldBe(2);
        delays.Delays.ShouldBeEmpty();
    }

    [Test]
    public void Build_WhenTwoTasksAreBlockedAtOnce_ShouldCountTheTimeOnce()
    {
        var facts = Facts("SHIP-2", "SHIP-3");
        facts.WithMove("SHIP-2", T0, "Active", StateCategory.InProgress).WithMove("SHIP-3", T0, "Active", StateCategory.InProgress);
        Blocked(facts, "SHIP-2", 2, 8);
        Blocked(facts, "SHIP-3", 4, 10);
        facts.WithMove("SHIP-2", T0.AddHours(20), "Resolved", StateCategory.Resolved)
            .WithMove("SHIP-3", T0.AddHours(20), "Resolved", StateCategory.Resolved);
        Done(facts, 20);

        var delays = Build(facts);

        delays.BuildHours.ShouldBe(20);
        delays.WaitingHours.ShouldBe(0);
        var delay = delays.Delays.ShouldHaveSingleItem();
        (delay.Kind, delay.Hours, delay.ShareOfBuild).ShouldBe((FeatureDelayKind.Blocked, 8, 0.4));
        var wait = delay.Waits.ShouldHaveSingleItem();
        (wait.From, wait.To, wait.PullRequestUrl).ShouldBe((T0.AddHours(2), T0.AddHours(10), null));
        wait.ItemKeys.ShouldBe(["SHIP-2", "SHIP-3"]);
    }

    [Test]
    public void Build_WhenTheFeatureIsLeftOpen_ShouldNotCountThatTime()
    {
        var facts = Facts("SHIP-2");
        Worked(facts, "SHIP-2", 0, 4);
        facts.WithMerge(T0.AddHours(8), PullRequest + "1", "SHIP-2");
        Done(facts, 100);

        var delays = Build(facts);

        delays.BuildHours.ShouldBe(8);
        delays.Delays.ShouldHaveSingleItem().Kind.ShouldBe(FeatureDelayKind.WaitingForMerge);
    }

    [Test]
    public void Build_WhenThePullRequestIsNotLinked_ShouldCallItBetweenTasks()
    {
        var facts = Facts("SHIP-2", "SHIP-3");
        Worked(facts, "SHIP-2", 0, 4);
        Worked(facts, "SHIP-3", 10, 14);
        Done(facts, 14);

        var delay = Build(facts).Delays.ShouldHaveSingleItem();

        delay.Kind.ShouldBe(FeatureDelayKind.BetweenTasks);
        var wait = delay.Waits.ShouldHaveSingleItem();
        (wait.Hours, wait.PullRequestUrl).ShouldBe((6, null));
        wait.ItemKeys.ShouldBe(["SHIP-2", "SHIP-3"]);
    }

    [Test]
    public void Build_WhenNothingStarted_ShouldHaveNoDelays()
    {
        var delays = Build(Facts("SHIP-2"));

        (delays.BuildHours, delays.WaitingHours).ShouldBe((0, 0));
        delays.Delays.ShouldBeEmpty();
    }

    [Test]
    public void Build_WhenASecondPullRequestMergesJustAfter_ShouldNameTheFirstOnTheLongWait()
    {
        var merged = T0.AddHours(22).AddMinutes(5);
        var facts = Facts("SHIP-2", "SHIP-3");
        Worked(facts, "SHIP-2", 0, 2);
        facts.WithMerge(T0.AddHours(22), PullRequest + "1", "SHIP-2").WithMerge(merged, PullRequest + "2", "SHIP-3")
            .WithMove("SHIP-3", merged, "Active", StateCategory.InProgress).WithMove("SHIP-3", T0.AddHours(24), "Resolved", StateCategory.Resolved);
        Done(facts, 24);

        var delays = Build(facts);

        delays.WaitingHours.ShouldBe(20.1);
        var delay = delays.Delays.ShouldHaveSingleItem();
        delay.Hours.ShouldBe(20.1);
        delay.Waits.Select(wait => (wait.PullRequestUrl, wait.Label)).ShouldBe([(PullRequest + "1", "20 h"), (PullRequest + "2", "5 min")]);
    }

    [Test]
    public void Build_WhenTheFirstTaskEndedAsItStarted_ShouldStillNameItBeforeThePause()
    {
        var facts = Facts("SHIP-2", "SHIP-3");
        Worked(facts, "SHIP-2", 0, 0);

        var delays = Build(facts, T0.AddHours(5));

        delays.Delays.ShouldHaveSingleItem().Waits.ShouldHaveSingleItem().ItemKeys.ShouldBe(["SHIP-2"]);
    }

    [Test]
    public void Build_WhenThereAreMoreThanTenWaits_ShouldListTheLongestTenAndCountThemAll()
    {
        var tasks = Enumerable.Range(2, 13).Select(number => $"SHIP-{number}").ToArray();
        var facts = Facts(tasks);
        var at = 0;
        for (var i = 0; i < tasks.Length; i++)
        {
            // One hour of work, after a pause of i hours: twelve pauses of 1 to 12 hours.
            Worked(facts, tasks[i], at + i, at + i + 1);
            at += i + 1;
        }

        Done(facts, at);

        var delay = Build(facts).Delays.ShouldHaveSingleItem();

        delay.Hours.ShouldBe(78);
        delay.Waits.Select(wait => wait.Hours).ShouldBe([12, 11, 10, 9, 8, 7, 6, 5, 4, 3]);
    }

    [Test]
    public void Build_WhenARunningFeatureIsStillWaiting_ShouldEndTheWaitNow()
    {
        var facts = Facts("SHIP-2", "SHIP-3");
        Worked(facts, "SHIP-2", 0, 4);

        var wait = Build(facts, T0.AddHours(10)).Delays.ShouldHaveSingleItem().Waits.ShouldHaveSingleItem();

        (wait.From, wait.To, wait.Hours).ShouldBe((T0.AddHours(4), T0.AddHours(10), 6));
        wait.ItemKeys.ShouldBe(["SHIP-2"]);
    }

    [Test]
    public void Build_WhenATaskIsStillBlocked_ShouldCountTheWaitUpToNow()
    {
        var facts = Facts("SHIP-2").WithMove("SHIP-2", T0, "Active", StateCategory.InProgress).WithBlockedTag("SHIP-2", T0.AddHours(2), true);

        var delay = Build(facts, T0.AddHours(10)).Delays.ShouldHaveSingleItem();

        delay.Kind.ShouldBe(FeatureDelayKind.Blocked);
        var wait = delay.Waits.ShouldHaveSingleItem();
        (wait.From, wait.To, wait.Hours).ShouldBe((T0.AddHours(2), T0.AddHours(10), 8));
    }
}
