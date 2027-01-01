using ShipLean.Application.Features.Timeline;
using ShipLean.Application.Features.Timeline.Build;
using ShipLean.Application.Features.Timeline.Facts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.TestSupport.Identity;
using ShipLean.TestSupport.Timeline;

namespace ShipLean.UnitTest.Timeline;

// The bars builder's rules (C1, C3, D2 to D5, D16): periods, bars, brackets, not started, key dates, gaps and the scale.
[TestFixture]
public class TimelineBarsTests
{
    private static readonly DateTimeOffset T0 = TimelineFactsBuilder.Start;
    private static readonly DateTimeOffset AsOf = T0.AddDays(10);
    private static readonly Guid Ana = new("00000000-0000-4000-8000-0000000000a1");
    private static readonly Guid Tom = new("00000000-0000-4000-8000-0000000000a2");

    private static TimelineFactsBuilder Facts() =>
        new TimelineFactsBuilder().WithPerson(Ana, "Ana Costa").WithPerson(Tom, "Tom Okafor").WithStory("SHIP-1", "Story", Tom).WithTask("SHIP-2", "SHIP-1", "Task", Ana);

    private static TimelineBarsPart Build(TimelineFactsBuilder facts, TimeZoneInfo? zone = null) => TimelineBars.Build(facts.Build(), AsOf, zone ?? TimeZoneInfo.Utc);

    private static TimelineBarDto OnlyBar(TimelineBarsPart part) => part.Bars.Single();

    private static void Active(TimelineFactsBuilder f, string key, double atHours) => f.WithMove(key, T0.AddHours(atHours), "Active", StateCategory.InProgress);

    private static void Resolved(TimelineFactsBuilder f, string key, double atHours) => f.WithMove(key, T0.AddHours(atHours), "Resolved", StateCategory.Resolved);

    [Test]
    public void Build_WhenReopenedAfterReview_ShouldEndAtLastResolved()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        Active(f, "SHIP-2", 30);
        Resolved(f, "SHIP-2", 33);

        var bar = OnlyBar(Build(f));

        bar.Start.ShouldBe(T0.AddHours(9));
        bar.End.ShouldBe(T0.AddHours(33));
        bar.State.ShouldBe(TimelineBarState.Resolved);
        bar.History.Select(h => h.State).ShouldBe([TimelinePeriodState.Active, TimelinePeriodState.Resolved, TimelinePeriodState.Active, TimelinePeriodState.Resolved]);
    }

    [Test]
    public void Bars_WhenTaskHasCommits_ShouldSetLastCommitToLatest()
    {
        var f = Facts().WithTask("SHIP-3", "SHIP-1", "Other");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 14);
        Active(f, "SHIP-3", 9);
        f.WithCommit("SHIP-2", T0.AddHours(10)).WithCommit("SHIP-2", T0.AddHours(11.5)).WithCommit("SHIP-2", T0.AddHours(10.5))
            .WithCommit("SHIP-3", T0.AddHours(20));

        var bar = Build(f).Bars.Single(b => b.Key == "SHIP-2");

        (bar.LastCommitAt, bar.LastCommitHours, bar.LastCommitLabel).ShouldBe((T0.AddHours(11.5), 11.5, "Mon 5 Oct, 11:30"));
    }

    [Test]
    public void Bars_WhenTaskHasNoCommitTime_ShouldLeaveLastCommitNull()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 14);

        var bar = OnlyBar(Build(f));

        (bar.LastCommitAt, bar.LastCommitHours, bar.LastCommitLabel).ShouldBe((null, null, null));
    }

    [Test]
    public void Build_WhenReopenedAndNotResolvedAgain_ShouldBeInFlight()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        Active(f, "SHIP-2", 30);

        var bar = OnlyBar(Build(f));

        bar.State.ShouldBe(TimelineBarState.InFlight);
        bar.End.ShouldBeNull();
        bar.EndHours.ShouldBeNull();
        bar.Hours.ShouldBe(231);
        bar.History[^1].To.ShouldBe(AsOf);
    }

    [Test]
    public void Build_WhenResolvedThenClosed_ShouldEndAtResolved()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        f.WithMove("SHIP-2", T0.AddHours(40), "Closed", StateCategory.Completed);

        var bar = OnlyBar(Build(f));

        bar.End.ShouldBe(T0.AddHours(12));
        bar.State.ShouldBe(TimelineBarState.Closed);
        bar.History.Select(h => h.State).ShouldBe([TimelinePeriodState.Active, TimelinePeriodState.Resolved, TimelinePeriodState.Closed]);
        bar.History[^1].To.ShouldBeNull();
    }

    [Test]
    public void Build_WhenClosedWithoutResolved_ShouldEndAtClosed()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        f.WithMove("SHIP-2", T0.AddHours(20), "Closed", StateCategory.Completed);

        var bar = OnlyBar(Build(f));

        bar.End.ShouldBe(T0.AddHours(20));
        bar.State.ShouldBe(TimelineBarState.Closed);
        bar.Inferred.ShouldBeFalse();
    }

    [Test]
    public void Build_WhenBlockedTagSetWhileActive_ShouldSplitABlockedPeriod()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        f.WithBlockedTag("SHIP-2", T0.AddHours(12), true).WithBlockedTag("SHIP-2", T0.AddHours(20), false);
        Resolved(f, "SHIP-2", 22);

        var history = OnlyBar(Build(f)).History;

        history.Select(h => h.State).ShouldBe([TimelinePeriodState.Active, TimelinePeriodState.Blocked, TimelinePeriodState.Active, TimelinePeriodState.Resolved]);
        history[1].StateName.ShouldBe("Active");
        history[1].Hours.ShouldBe(8);
        history[1].DurationLabel.ShouldBe("8 h");
        history[1].FromLabel.ShouldBe("Mon 5 Oct, 12:00");
    }

    [Test]
    public void Build_WhenTwoBlockedPeriods_ShouldShowBoth()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        f.WithBlockedTag("SHIP-2", T0.AddHours(10), true).WithBlockedTag("SHIP-2", T0.AddHours(12), false)
            .WithBlockedTag("SHIP-2", T0.AddHours(14), true).WithBlockedTag("SHIP-2", T0.AddHours(16), false);
        Resolved(f, "SHIP-2", 18);

        OnlyBar(Build(f)).History.Count(h => h.State == TimelinePeriodState.Blocked).ShouldBe(2);
    }

    [Test]
    public void Build_WhenBlockedNeverCleared_ShouldRunToAsOf()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        f.WithBlockedTag("SHIP-2", T0.AddHours(12), true);

        var last = OnlyBar(Build(f)).History[^1];

        last.State.ShouldBe(TimelinePeriodState.Blocked);
        last.To.ShouldBe(AsOf);
    }

    [Test]
    public void Build_WhenClosedWithoutStart_ShouldBeInferredDiamond()
    {
        var f = Facts();
        f.WithMove("SHIP-2", T0.AddHours(30), "Closed", StateCategory.Completed);

        var bar = OnlyBar(Build(f));

        bar.Inferred.ShouldBeTrue();
        bar.Start.ShouldBeNull();
        bar.StartHours.ShouldBeNull();
        bar.Hours.ShouldBeNull();
        bar.DurationLabel.ShouldBeNull();
        bar.End.ShouldBe(T0.AddHours(30));
        bar.EndHours.ShouldBe(6);
        bar.EndLabel.ShouldBe("Tue 6 Oct, 06:00");
        bar.History.Single().State.ShouldBe(TimelinePeriodState.Closed);
    }

    [Test]
    public void Build_WhenNeverStarted_ShouldBeNotStarted()
    {
        var part = Build(Facts().WithStory("SHIP-3", "Idle story"));

        part.Bars.ShouldBeEmpty();
        part.NotStarted.Select(n => (n.Key, n.Type, n.Parent)).ShouldBe([("SHIP-3", WorkItemTypeId.Story, (string?)null), ("SHIP-2", WorkItemTypeId.Task, "SHIP-1")]);
    }

    [Test]
    public void Build_WhenRemoved_ShouldLeaveItOut()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        f.WithMove("SHIP-2", T0.AddHours(12), "Removed", StateCategory.Removed);

        var part = Build(f);

        part.Bars.ShouldBeEmpty();
        part.NotStarted.Select(n => n.Key).ShouldNotContain("SHIP-2");
    }

    [Test]
    public void Build_WhenStoryHasOpenTask_ShouldLeaveBracketEndNull()
    {
        var f = Facts().WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        Active(f, "SHIP-3", 10);

        var story = Build(f).Stories.Single();

        story.Start.ShouldBe(T0.AddHours(9));
        story.End.ShouldBeNull();
        story.Hours.ShouldBe(231);
        story.Tasks.ShouldBe(["SHIP-2", "SHIP-3"]);
    }

    [Test]
    public void Build_WhenANeverStartedTaskIsClosedLater_ShouldNotStretchTheBracket()
    {
        var f = Facts().WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        f.WithMove("SHIP-3", T0.AddHours(50), "Closed", StateCategory.Completed);

        var story = Build(f).Stories.Single();

        story.Start.ShouldBe(T0.AddHours(9));
        story.End.ShouldBe(T0.AddHours(12));
        story.Hours.ShouldBe(3);
    }

    [Test]
    public void Build_WhenANeverStartedTaskHasACommit_ShouldEndTheBracketAtTheCommit()
    {
        var f = Facts().WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        f.WithCommit("SHIP-3", T0.AddHours(14)).WithMove("SHIP-3", T0.AddHours(50), "Closed", StateCategory.Completed);

        Build(f).Stories.Single().End.ShouldBe(T0.AddHours(14));
    }

    [Test]
    public void Build_WhenAFinishedStoryHasATaskNobodyStarted_ShouldEndAtItsLastWork()
    {
        var f = Facts().WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        f.WithMove("SHIP-1", T0.AddHours(13), "Closed", StateCategory.Completed);

        var part = Build(f);

        part.Stories.Single().End.ShouldBe(T0.AddHours(12));
        part.NotStarted.Select(n => n.Key).ShouldBe(["SHIP-3"]);
    }

    [Test]
    public void Build_WhenAnOpenStoryHasATaskNobodyStarted_ShouldLeaveBracketEndNull()
    {
        var f = Facts().WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);

        Build(f).Stories.Single().End.ShouldBeNull();
    }

    private static (double Building, double Merge, double Between, double LeftOpen) SplitOf(TimelineFactsBuilder f)
    {
        var split = Build(f).Execution.Split.ShouldNotBeNull();
        return (split.Building.Hours, split.WaitingForMerge.Hours, split.BetweenTasks.Hours, split.LeftOpen.Hours);
    }

    // Two waves with a merge between them, leftovers closed with the Feature weeks later (SHIP-1398's shape). Mutation: count the
    // never-started task's close as work, or drop the merges.
    [Test]
    public void Split_WhenMergesAndALateClose_ShouldSeparateBuildingWaitingPausesAndLeftOpen()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed).WithTask("SHIP-3", "SHIP-1").WithTask("SHIP-4", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        f.WithMerge(T0.AddHours(16));
        Active(f, "SHIP-3", 17);
        Resolved(f, "SHIP-3", 19);
        f.WithMerge(T0.AddHours(20));
        f.WithMove("SHIP-4", T0.AddHours(219), "Closed", StateCategory.Completed);
        f.WithMove("SHIP-99", T0.AddHours(220), "Done", StateCategory.Completed);

        SplitOf(f).ShouldBe((5, 5, 1, 200));
        Build(f).Execution.Split!.LeftOpen.Label.ShouldBe("8.3 days");
    }

    [Test]
    public void Split_WhenTasksOverlap_ShouldCountTheTimeOnce()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed).WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 15);
        Active(f, "SHIP-3", 10);
        Resolved(f, "SHIP-3", 12);
        f.WithMove("SHIP-99", T0.AddHours(15), "Done", StateCategory.Completed);

        SplitOf(f).ShouldBe((6, 0, 0, 0));
    }

    [Test]
    public void Split_WhenMoreTasksAreToStart_ShouldCallThePauseBetweenTasks()
    {
        var f = Facts().WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);

        SplitOf(f).ShouldBe((3, 0, 228, 0));
    }

    [Test]
    public void Split_WhenATaskIsInFlight_ShouldBuildToAsOf()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);

        SplitOf(f).ShouldBe((231, 0, 0, 0));
    }

    // SHIP-2838's shape: a task approved but never moved out of Active, and the merge hours after the last work. Mutation: run a task
    // that is still Active to the finish.
    [Test]
    public void Split_WhenAnApprovedTaskIsLeftActive_ShouldCountTheWaitForTheMerge()
    {
        var f = LeftActive();
        f.WithReview("SHIP-2", T0.AddHours(11), ReviewVerdict.ChangesRequested, Tom).WithReview("SHIP-2", T0.AddHours(12), ReviewVerdict.Approved, Tom);

        SplitOf(f).ShouldBe((5, 12, 0, 1));
        Build(f).Bars.Single(b => b.Key == "SHIP-2").State.ShouldBe(TimelineBarState.InFlight);
    }

    [Test]
    public void Split_WhenAnApprovedTaskLeftActiveHasALaterCommit_ShouldBuildToTheCommit()
    {
        var f = LeftActive();
        f.WithReview("SHIP-2", T0.AddHours(12), ReviewVerdict.Approved, Tom).WithCommit("SHIP-2", T0.AddHours(16));

        SplitOf(f).ShouldBe((7, 10, 0, 1));
    }

    // Work went on after the approval, or there never was one, so the task is open until the finish.
    [TestCase("no review")]
    [TestCase("changes requested after it")]
    [TestCase("reopened after it")]
    [TestCase("blocked after it")]
    public void Split_WhenATaskLeftActiveIsNotApprovedAsItStands_ShouldBuildToTheFinish(string what)
    {
        var f = LeftActive();
        if (what != "no review")
        {
            f.WithReview("SHIP-2", T0.AddHours(11), ReviewVerdict.Approved, Tom);
        }

        switch (what)
        {
            case "changes requested after it":
                f.WithReview("SHIP-2", T0.AddHours(12), ReviewVerdict.ChangesRequested, Tom);
                break;
            case "reopened after it":
                Resolved(f, "SHIP-2", 12);
                Active(f, "SHIP-2", 13);
                break;
            case "blocked after it":
                f.WithBlockedTag("SHIP-2", T0.AddHours(12), true);
                break;
        }

        SplitOf(f).ShouldBe((18, 0, 0, 0));
    }

    // SHIP-2 starts at 9 and never leaves Active; SHIP-3 is worked on from 10 to 14; the merge is at 26 and the finish at 27.
    private static TimelineFactsBuilder LeftActive()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed).WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Active(f, "SHIP-3", 10);
        Resolved(f, "SHIP-3", 14);
        f.WithMerge(T0.AddHours(26));
        f.WithMove("SHIP-99", T0.AddHours(27), "Done", StateCategory.Completed);
        return f;
    }

    private static (DateTimeOffset? End, double? Hours, string? Label) BuiltOf(TimelineFactsBuilder f)
    {
        var execution = Build(f).Execution;
        return (execution.BuiltEnd, execution.BuiltHours, execution.BuiltLabel);
    }

    // SHIP-2 is worked on from 9 to 11 and the Feature is closed a week after that.
    private static TimelineFactsBuilder ClosedAWeekLater()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed);
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 11);
        f.WithMove("SHIP-99", T0.AddHours(11 + (7 * 24)), "Done", StateCategory.Completed);
        return f;
    }

    // SW-1392's shape: about 2 hours of work in a Feature closed 7 days later. Mutation: end the build at the finish.
    [Test]
    public void Built_WhenClosedAWeekAfterTwoHoursOfWork_ShouldBeTwoHoursAsTheBarsAre()
    {
        var f = ClosedAWeekLater();

        BuiltOf(f).ShouldBe((T0.AddHours(11), 2, "2 h"));
        OnlyBar(Build(f)).DurationLabel.ShouldBe("2 h");
        SplitOf(f).ShouldBe((2, 0, 0, 168));
        Build(f).Execution.CalendarDays.ShouldBe(7.1);
    }

    [Test]
    public void Built_WhenTheLastMergeIsAfterTheLastTask_ShouldEndAtTheMerge()
    {
        var f = ClosedAWeekLater().WithMerge(T0.AddHours(13.5)).WithMerge(T0.AddHours(12));

        BuiltOf(f).ShouldBe((T0.AddHours(13.5), 4.5, "4.5 h"));
    }

    [Test]
    public void Built_WhenTheLastMergeIsBeforeTheLastTaskEnded_ShouldEndAtTheTask()
    {
        var f = ClosedAWeekLater().WithMerge(T0.AddHours(10));

        BuiltOf(f).ShouldBe((T0.AddHours(11), 2, "2 h"));
    }

    // D2: a pull request merged after the close is still work. Mutation: leave out what is after the finish.
    [Test]
    public void Built_WhenAMergeIsAfterTheFinish_ShouldEndAtTheMerge()
    {
        var f = ClosedAWeekLater().WithMerge(T0.AddHours(9 + (8 * 24)));

        BuiltOf(f).ShouldBe((T0.AddHours(9 + (8 * 24)), 192, "8 days"));
    }

    // SHIP-3 was resolved at 14; SHIP-2 never left Active, but was approved at 16. Mutation: drop ApprovedEnd.
    [Test]
    public void Built_WhenAnApprovedTaskIsLeftActive_ShouldEndAtTheApproval()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed).WithTask("SHIP-3", "SHIP-1");
        Active(f, "SHIP-2", 9);
        Active(f, "SHIP-3", 10);
        Resolved(f, "SHIP-3", 14);
        f.WithReview("SHIP-2", T0.AddHours(16), ReviewVerdict.Approved, Tom);
        f.WithMove("SHIP-99", T0.AddHours(200), "Done", StateCategory.Completed);

        BuiltOf(f).ShouldBe((T0.AddHours(16), 7, "7 h"));
    }

    // Mutation: count the close of a task nobody started as work.
    [Test]
    public void Built_WhenANeverStartedTaskIsClosedInACleanUp_ShouldLeaveItsCloseOut()
    {
        var f = ClosedAWeekLater().WithTask("SHIP-3", "SHIP-1");
        f.WithMove("SHIP-3", T0.AddHours(178), "Closed", StateCategory.Completed);

        BuiltOf(f).ShouldBe((T0.AddHours(11), 2, "2 h"));
    }

    // Nothing says when the work ended, so the build runs to the finish, as the split's building does. Mutation: give no build time.
    [Test]
    public void Built_WhenNoTaskIsFinishedAndNothingMerged_ShouldEndAtTheFinish()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed).WithMerge(T0.AddHours(8));
        Active(f, "SHIP-2", 9);
        f.WithMove("SHIP-99", T0.AddHours(14), "Done", StateCategory.Completed);

        BuiltOf(f).ShouldBe((T0.AddHours(14), 5, "5 h"));
        SplitOf(f).ShouldBe((5, 0, 0, 0));
    }

    // Mutation: drop the check against the start, which makes the build time negative.
    [Test]
    public void Built_WhenTheOnlyTaskStartedAfterTheFinish_ShouldBeNull()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed);
        f.WithMove("SHIP-99", T0.AddHours(8), "Done", StateCategory.Completed);
        Active(f, "SHIP-2", 9);

        BuiltOf(f).ShouldBe((null, null, null));
    }

    // Every task is done and merged, but the Feature is open. Mutation: give a build time without a finish.
    [Test]
    public void Built_WhenTheFeatureIsStillOpen_ShouldBeNull()
    {
        var f = Facts().WithMerge(T0.AddHours(12));
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 11);

        BuiltOf(f).ShouldBe((null, null, null));
    }

    [Test]
    public void Built_WhenNothingStarted_ShouldBeNull()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed).WithMerge(T0.AddHours(12));
        f.WithMove("SHIP-99", T0.AddHours(14), "Done", StateCategory.Completed);

        BuiltOf(f).ShouldBe((null, null, null));
    }

    [Test]
    public void Build_WhenStoryAllNotStarted_ShouldHaveNullBracket()
    {
        var part = Build(Facts());

        var story = part.Stories.Single();
        story.Start.ShouldBeNull();
        story.End.ShouldBeNull();
        story.Hours.ShouldBeNull();
        story.Tasks.ShouldBeEmpty();
        part.NotStarted.Single().Key.ShouldBe("SHIP-2");
    }

    [Test]
    public void Build_WhenNoPlanCaptured_ShouldTakePlannedFromFirstChild()
    {
        var f = Facts().WithStory("SHIP-5", "Later", null, T0.AddDays(3));

        var planned = Build(f).KeyDates[1];

        planned.At.ShouldBe(T0);
        planned.Source.ShouldBe("First stories created (no captured plan)");
    }

    [Test]
    public void Build_WhenPlanCaptured_ShouldUseIt()
    {
        var planned = Build(Facts().WithPlanApplied(T0.AddHours(5))).KeyDates[1];

        planned.At.ShouldBe(T0.AddHours(5));
        planned.Source.ShouldBe("Plan captured: 1 story or bug, 1 task");
    }

    [Test]
    public void Planned_WhenPlanCaptured_ShouldCountStoriesBugsAndTasksLeavingRemovedOut()
    {
        var f = Facts().WithPlanApplied(T0.AddHours(5))
            .WithStory("SHIP-3", "Idle story").WithBug("SHIP-4", "Bug").WithTask("SHIP-5", "SHIP-4").WithTask("SHIP-6", "SHIP-3")
            .WithTask("SHIP-7", "SHIP-1", "Dropped", null, "Removed", StateCategory.Removed)
            .WithStory("SHIP-8", "Dropped story", null, null, "Removed", StateCategory.Removed).WithTask("SHIP-9", "SHIP-8");
        Active(f, "SHIP-2", 9);

        Build(f).KeyDates[1].Source.ShouldBe("Plan captured: 3 stories and bugs, 3 tasks");
    }

    [Test]
    public void Planned_WhenPlanCapturedWithOneStoryAndOneTask_ShouldUseSingulars()
    {
        Build(Facts().WithPlanApplied(T0.AddHours(5))).KeyDates[1].Source.ShouldBe("Plan captured: 1 story or bug, 1 task");
    }

    [Test]
    public void Planned_WhenNoPlanCaptured_ShouldSayFirstStoriesCreated()
    {
        Build(Facts()).KeyDates[1].Source.ShouldBe("First stories created (no captured plan)");
    }

    [Test]
    public void AsOfLabel_WhenViewerSevenHoursAheadOfUtc_ShouldLabelTheLocalDayAndTime()
    {
        // Thu 15 Oct 20:00 UTC is Fri 16 Oct 03:00 in Bangkok.
        var view = TimelineBuilder.Build(Facts().Build(), AsOf.AddHours(20), ViewerZoneTestData.Bangkok);

        view.AsOfLabel.ShouldBe("Fri 16 Oct, 03:00");
    }

    [Test]
    public void ShortLabel_WhenScaleDrawn_ShouldBeDayAndMonthOnly()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);

        var days = Build(f).Scale.Days;

        days[0].ShortLabel.ShouldBe("5 Oct");
        days.Select(d => d.ShortLabel).ShouldBe(days.Select(d => d.Label[4..]));
    }

    [Test]
    public void WeekStart_WhenUtcSundayEveningIsLocalMonday_ShouldBeTrueOnLocalMondaysOnly()
    {
        // Sun 4 Oct 20:00 UTC is Mon 5 Oct 03:00 in Bangkok.
        var f = Facts();
        Active(f, "SHIP-2", -4);

        var utc = Build(f).Scale.Days;
        var bangkok = Build(f, ViewerZoneTestData.Bangkok).Scale.Days;

        utc[0].Label.ShouldBe("Sun 4 Oct");
        utc[0].WeekStart.ShouldBeFalse();
        bangkok[0].Label.ShouldBe("Mon 5 Oct");
        bangkok[0].WeekStart.ShouldBeTrue();
        bangkok.Where(d => d.WeekStart).Select(d => d.Label).ShouldBe(["Mon 5 Oct", "Mon 12 Oct"]);
        utc.Where(d => d.WeekStart).Select(d => d.Label).ShouldBe(["Mon 5 Oct", "Mon 12 Oct"]);
    }

    [Test]
    public void NotStarted_WhenTaskAssigned_ShouldGiveThePersonEvenAfterAnAgentMove()
    {
        var f = Facts();
        f.WithMove("SHIP-2", T0.AddHours(1), "New", StateCategory.Proposed, agentName: "Claude Code");

        var item = Build(f).NotStarted.Single(n => n.Key == "SHIP-2");

        item.Assignee.ShouldBe(new TimelinePersonDto(Ana, "Ana Costa", false));
    }

    [Test]
    public void NotStarted_WhenUnassigned_ShouldGiveNullAssignee()
    {
        var part = Build(Facts().WithTask("SHIP-3", "SHIP-1", "Nobody's").WithStory("SHIP-4", "Idle story"));

        part.NotStarted.Single(n => n.Key == "SHIP-3").Assignee.ShouldBeNull();
        part.NotStarted.Single(n => n.Key == "SHIP-4").Assignee.ShouldBeNull();
    }

    [Test]
    public void NotStarted_WhenStoryAssigned_ShouldGiveThePerson()
    {
        var part = Build(Facts().WithStory("SHIP-4", "Idle story", Tom));

        part.NotStarted.Single(n => n.Key == "SHIP-4").Assignee.ShouldBe(new TimelinePersonDto(Tom, "Tom Okafor", false));
    }

    [Test]
    public void Build_WhenPlanCapturedByAnAgent_ShouldNameTheAgent()
    {
        var planned = Build(Facts().WithPlanApplied(T0.AddHours(5)).WithPlannedBy(agentName: "Claude Code")).KeyDates[1];

        planned.By.ShouldBe(new TimelinePersonDto(null, "Claude Code", true));
    }

    [Test]
    public void Build_WhenFirstStoryAddedByAPerson_ShouldNameThePerson()
    {
        var planned = Build(Facts().WithPlannedBy(Ana)).KeyDates[1];

        planned.Source.ShouldBe("First stories created (no captured plan)");
        planned.By.ShouldBe(new TimelinePersonDto(Ana, "Ana Costa", false));
    }

    [Test]
    public void Build_WhenNobodyIsKnownToHavePlanned_ShouldLeavePlannedByNull()
    {
        Build(Facts().WithPlanApplied(T0.AddHours(5))).KeyDates[1].By.ShouldBeNull();
    }

    [Test]
    public void Build_WhenNoStoriesAndNoPlan_ShouldLeavePlannedNull()
    {
        var planned = TimelineBars.Build(new TimelineFactsBuilder().Build(), AsOf, TimeZoneInfo.Utc).KeyDates[1];

        planned.At.ShouldBeNull();
        planned.Source.ShouldBeNull();
    }

    [Test]
    public void Build_WhenNothingStarted_ShouldNullLaterGapsWithoutSoFar()
    {
        var part = Build(Facts().WithPlanApplied(T0.AddHours(6)));

        part.Gaps.Count.ShouldBe(3);
        part.Gaps[0].Label.ShouldBe("6 hours");
        part.Gaps[1].SoFar.ShouldBeTrue();
        part.Gaps[2].Days.ShouldBeNull();
        part.Gaps[2].Label.ShouldBeNull();
        part.Gaps[2].SoFar.ShouldBeFalse();
        part.Execution.ShouldBe(new TimelineExecutionDto(null, null, null));
    }

    [Test]
    public void Build_WhenRunning_ShouldMarkLastGapSoFar()
    {
        var f = Facts().WithPlanApplied(T0);
        Active(f, "SHIP-2", 12);

        var part = Build(f);

        part.Finished.ShouldBeFalse();
        part.Gaps[1].Label.ShouldBe("12 hours");
        part.Gaps[2].SoFar.ShouldBeTrue();
        part.Gaps[2].Days.ShouldBe(9.5);
        part.Gaps[2].Label.ShouldBe("9.5 days");
        part.Execution.End.ShouldBeNull();
        part.Execution.CalendarDays.ShouldBe(9.5);
        part.KeyDates[3].At.ShouldBeNull();
    }

    [Test]
    public void Build_WhenFinished_ShouldTakeTheLastCompletedMove()
    {
        var f = Facts().WithFeature("SHIP-99", "Coupons", "Done", StateCategory.Completed, T0, Ana);
        Active(f, "SHIP-2", 9);
        f.WithMove("SHIP-99", T0.AddHours(100), "Done", StateCategory.Completed, null, Tom);

        var part = Build(f);

        part.Finished.ShouldBeTrue();
        part.KeyDates[3].At.ShouldBe(T0.AddHours(100));
        part.KeyDates[3].Source.ShouldBe("Feature moved to Done");
        part.KeyDates[3].By!.Name.ShouldBe("Tom Okafor");
        part.KeyDates[0].By!.Name.ShouldBe("Ana Costa");
        part.KeyDates[0].DayLabel.ShouldBe("Mon 5 Oct");
        part.KeyDates[2].Source.ShouldBe("SHIP-2 moved to Active");
    }

    [Test]
    public void Build_WhenFeatureReopened_ShouldLeaveFinishedNull()
    {
        var f = Facts().WithFeature("SHIP-99", "Coupons", "Active", StateCategory.InProgress);
        Active(f, "SHIP-2", 9);
        f.WithMove("SHIP-99", T0.AddHours(100), "Done", StateCategory.Completed);
        f.WithMove("SHIP-99", T0.AddHours(120), "Active", StateCategory.InProgress);

        var part = Build(f);

        part.Finished.ShouldBeFalse();
        part.KeyDates[3].At.ShouldBeNull();
        part.Scale.NowHours.ShouldNotBeNull();
    }

    [Test]
    public void Build_WhenStartedByAgent_ShouldNameTheAgent()
    {
        var f = Facts();
        f.WithMove("SHIP-2", T0.AddHours(9), "Active", StateCategory.InProgress, "Claude Code", Ana);

        var bar = OnlyBar(Build(f));

        bar.Assignee.ShouldBe(new TimelinePersonDto(null, "Claude Code", true));
        Build(Facts().WithMove("SHIP-2", T0.AddHours(9), "Active", StateCategory.InProgress)).Bars.Single().Assignee!.Name.ShouldBe("Ana Costa");
        Build(f).Stories.Single().Assignee!.Name.ShouldBe("Tom Okafor");
    }

    [Test]
    public void Build_ShouldMarkSaturdayAndSundayAsWeekend()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);

        var days = Build(f).Scale.Days;

        days.Where(d => d.Weekend).Select(d => d.Label).ShouldBe(["Sat 10 Oct", "Sun 11 Oct"]);
        days[0].Label.ShouldBe("Mon 5 Oct");
        days[0].DayOfMonth.ShouldBe("5");
        days.Count.ShouldBe(11);
    }

    [Test]
    public void Build_WhenZoneHasDst_ShouldGiveThatDay23Hours()
    {
        var sydney = TimeZoneInfo.FindSystemTimeZoneById("Australia/Sydney");
        var f = new TimelineFactsBuilder().WithPerson(Ana, "Ana").WithStory("SHIP-1").WithTask("SHIP-2", "SHIP-1", "T", Ana);
        // Saturday 3 Oct 2026 09:00 in Sydney (+10) is 23:00 UTC on 2 Oct; DST starts 02:00 on Sunday 4 Oct.
        f.WithMove("SHIP-2", new DateTimeOffset(2026, 10, 2, 23, 0, 0, TimeSpan.Zero), "Active", StateCategory.InProgress);
        f.WithMove("SHIP-2", new DateTimeOffset(2026, 10, 5, 1, 0, 0, TimeSpan.Zero), "Resolved", StateCategory.Resolved);
        f.WithFeature("SHIP-99", "F", "Done", StateCategory.Completed, T0, null);
        f.WithMove("SHIP-99", new DateTimeOffset(2026, 10, 5, 1, 0, 0, TimeSpan.Zero), "Done", StateCategory.Completed);

        var scale = TimelineBars.Build(f.Build(), AsOf, sydney).Scale;

        scale.Days.Select(d => d.Label).ShouldBe(["Sat 3 Oct", "Sun 4 Oct", "Mon 5 Oct"]);
        scale.Days.Select(d => d.StartHours).ShouldBe([0, 24, 47]);
        scale.EndHours.ShouldBe(47 + 24);
        scale.Start.ShouldBe(new DateTimeOffset(2026, 10, 2, 14, 0, 0, TimeSpan.Zero));
    }

    [Test]
    public void Build_WhenRunning_ShouldSetNowHours()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);

        var scale = Build(f).Scale;

        scale.NowHours.ShouldBe(240);
        scale.EndHours.ShouldBe(264);
        scale.Start.ShouldBe(T0);
    }

    [Test]
    public void Build_WhenFinished_ShouldNullNowHours()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed);
        Active(f, "SHIP-2", 9);
        f.WithMove("SHIP-99", T0.AddHours(60), "Done", StateCategory.Completed);

        var scale = Build(f).Scale;

        scale.NowHours.ShouldBeNull();
        scale.EndHours.ShouldBe(72);
        scale.Days.Count.ShouldBe(3);
    }

    [Test]
    public void Build_WhenAllWorkEndedWeeksAgoAndFeatureStillOpen_ShouldEndTheAxisAtTheLastClose()
    {
        // SHIP-2457: the axis spans the work, not up to today, once nothing is in flight.
        var f = Facts().WithFeature("SHIP-99", "F", "Active", StateCategory.InProgress).WithTask("SHIP-3", "SHIP-1", "Diamond", Ana);
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        f.WithMove("SHIP-2", T0.AddHours(20), "Closed", StateCategory.Completed);
        f.WithMove("SHIP-3", T0.AddHours(30), "Closed", StateCategory.Completed);

        var scale = TimelineBars.Build(f.Build(), T0.AddDays(40), TimeZoneInfo.Utc).Scale;

        scale.Start.ShouldBe(T0);
        scale.EndHours.ShouldBe(48);
        scale.Days.Count.ShouldBe(2);
        scale.NowHours.ShouldBeNull();
    }

    [Test]
    public void Build_WhenFeatureClosedWeeksAfterItsWork_ShouldEndTheAxisAtTheLastClose()
    {
        var f = Facts().WithFeature("SHIP-99", "F", "Done", StateCategory.Completed);
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 30);
        f.WithMove("SHIP-99", T0.AddDays(30), "Done", StateCategory.Completed);

        var scale = TimelineBars.Build(f.Build(), T0.AddDays(40), TimeZoneInfo.Utc).Scale;

        scale.EndHours.ShouldBe(48);
        scale.NowHours.ShouldBeNull();
    }

    [Test]
    public void Build_WhenReviewedAfterItsLastClose_ShouldKeepTheReviewOnTheAxis()
    {
        var f = Facts();
        Active(f, "SHIP-2", 9);
        Resolved(f, "SHIP-2", 12);
        f.WithReview("SHIP-2", T0.AddHours(50), ReviewVerdict.Approved, Tom, null, null);

        var scale = TimelineBars.Build(f.Build(), T0.AddDays(40), TimeZoneInfo.Utc).Scale;

        scale.EndHours.ShouldBe(72);
    }

    [Test]
    public void Build_WhenNothingStarted_ShouldDrawAsOfDay()
    {
        var scale = Build(Facts()).Scale;

        scale.Days.Count.ShouldBe(1);
        scale.Days[0].Label.ShouldBe("Thu 15 Oct");
        scale.Start.ShouldBe(T0.AddDays(10));
    }

    [Test]
    public void Build_WhenViewerIsInBangkok_ShouldKeepSprintBandsOnUtcMidnightAndLabelTheAxisInBangkok()
    {
        TimelineScaleDto ScaleIn(TimeZoneInfo zone)
        {
            var f = Facts().WithSprint("Sprint 2", new DateOnly(2026, 10, 7), new DateOnly(2026, 10, 8));
            Active(f, "SHIP-2", 9);
            return Build(f, zone).Scale;
        }

        var utc = ScaleIn(TimeZoneInfo.Utc);
        var bangkok = ScaleIn(ViewerZoneTestData.Bangkok);

        // D8: a sprint's days are UTC days, so the band is 7 Oct 00:00 UTC to 9 Oct 00:00 UTC whoever looks.
        BandInstants(utc).ShouldBe((T0.AddDays(2), T0.AddDays(4)));
        BandInstants(bangkok).ShouldBe(BandInstants(utc));
        bangkok.Days[0].Label.ShouldBe(utc.Days[0].Label);
        bangkok.Start.ShouldBe(utc.Start.AddHours(-7));
    }

    private static (DateTimeOffset Start, DateTimeOffset End) BandInstants(TimelineScaleDto scale)
    {
        var band = scale.Sprints.ShouldHaveSingleItem();
        return (scale.Start.AddHours(band.StartHours), scale.Start.AddHours(band.EndHours));
    }

    [Test]
    public void Build_ShouldClipSprintBandsToTheDaysDrawn()
    {
        var f = Facts().WithSprint("Sprint 1", new DateOnly(2026, 9, 28), new DateOnly(2026, 10, 6))
            .WithSprint("Sprint 2", new DateOnly(2026, 10, 7), new DateOnly(2026, 10, 30))
            .WithSprint("Old", new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 14));
        Active(f, "SHIP-2", 9);

        Build(f).Scale.Sprints.ShouldBe([new TimelineSprintDto("Sprint 1", 0, 48), new TimelineSprintDto("Sprint 2", 48, 264)]);
    }

    [Test]
    public void Build_ShouldRoundHoursToOneDecimalAndLabelThem()
    {
        var f = Facts();
        f.WithMove("SHIP-2", T0.AddHours(9).AddMinutes(10), "Active", StateCategory.InProgress);
        f.WithMove("SHIP-2", T0.AddHours(11).AddMinutes(40), "Resolved", StateCategory.Resolved);
        f.WithReview("SHIP-2", T0.AddDays(1).AddHours(10), ReviewVerdict.Approved, Tom, null, "ok");

        var bar = OnlyBar(Build(f));

        bar.StartHours.ShouldBe(9.2);
        bar.EndHours.ShouldBe(11.7);
        bar.Hours.ShouldBe(2.5);
        bar.StartLabel.ShouldBe("Mon 5 Oct, 09:10");
        bar.DurationLabel.ShouldBe("2.5 h");
        bar.Reviews.Single().AtHours.ShouldBe(34);
        bar.Reviews.Single().By.Name.ShouldBe("Tom Okafor");
        bar.Reviews.Single().Note.ShouldBe("ok");
    }

    [Test]
    public void Build_ShouldOrderStoriesByBracketStartWithUnstartedLast()
    {
        var f = new TimelineFactsBuilder().WithStory("SHIP-1").WithStory("SHIP-2").WithStory("SHIP-3")
            .WithTask("SHIP-11", "SHIP-1").WithTask("SHIP-12", "SHIP-2").WithTask("SHIP-13", "SHIP-3");
        Active(f, "SHIP-12", 5);
        Active(f, "SHIP-13", 20);

        var part = Build(f);

        part.Stories.Select(s => s.Key).ShouldBe(["SHIP-2", "SHIP-3", "SHIP-1"]);
        part.Bars.Select(b => b.Key).ShouldBe(["SHIP-12", "SHIP-13"]);
    }
}
