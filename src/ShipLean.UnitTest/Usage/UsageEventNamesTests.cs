using System.Reflection;
using System.Text.RegularExpressions;
using ShipLean.Contracts.Usage;

namespace ShipLean.UnitTest.Usage;

[TestFixture]
public class UsageEventNamesTests
{
    private static readonly Regex Pattern = new("^[a-z]+(_[a-z]+)*\\.[a-z]+(_[a-z]+)*$", RegexOptions.None, TimeSpan.FromSeconds(1));

    private static string[] Constants()
        => [.. typeof(UsageEventNames).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!)];

    [Test]
    public void Names_WhenChecked_ShouldMatchPatternAndFitUmamisLimit()
    {
        foreach (var name in UsageEventNames.All)
        {
            Pattern.IsMatch(name).ShouldBeTrue(name);
            name.Length.ShouldBeLessThanOrEqualTo(50, name);
        }
    }

    [Test]
    public void Names_WhenChecked_ShouldBeUnique()
    {
        var constants = Constants();

        constants.Distinct().Count().ShouldBe(constants.Length);
    }

    [Test]
    public void All_WhenChecked_ShouldEqualTheConstantsFoundByReflection()
    {
        UsageEventNames.All.SetEquals(Constants()).ShouldBeTrue();
        UsageEventNames.All.Count.ShouldBeGreaterThan(80);
    }

    // SHIP-1620's events (C12), pinned so the mapping tasks and the docs' event table agree on the wire names.
    [Test]
    public void AgentSessionTroubleshootingNames_ShouldBePinned()
    {
        (UsageEventNames.AgentSessionViewed, UsageEventNames.InstanceAgentConnectionTested, UsageEventNames.AgentSessionRunLogUploaded)
            .ShouldBe(("agent_session.viewed", "instance.agent_connection_tested", "agent_session.run_log_uploaded"));
    }

    // The Rituals events (C4), pinned so the mapping tasks and the docs' event table agree on the wire names.
    [Test]
    public void RitualNames_ShouldBePinned()
    {
        (UsageEventNames.RitualSaved, UsageEventNames.RitualSwitched, UsageEventNames.RitualRunStarted, UsageEventNames.RitualRunOpened,
            UsageEventNames.RitualRunAnswered, UsageEventNames.RitualRunStopped, UsageEventNames.RitualsSettingChanged)
            .ShouldBe(("ritual.saved", "ritual.switched", "ritual.run_started", "ritual.run_opened", "ritual.run_answered", "ritual.run_stopped", "rituals.setting_changed"));
    }

    // SHIP-3175's event, pinned so the settings save and the docs' event table agree on the wire name.
    [Test]
    public void UiSourceFoldersName_ShouldBePinned()
    {
        UsageEventNames.FindingsSettingChanged.ShouldBe("findings.setting_changed");
        UsageEventNames.UiSourceFoldersSettingChanged.ShouldBe("project.ui_source_folders_changed");
    }

    // SHIP-3176's event, pinned so update_progress and the docs' event table agree on the wire name.
    [Test]
    public void StoryReviewCheckName_ShouldBePinned()
    {
        UsageEventNames.StoryReviewChecked.ShouldBe("story.review_checked");
    }

    // The automation run's event and its properties, pinned so the tasks that track it agree on the wire names.
    [Test]
    public void AutomationNames_ShouldBePinned()
    {
        (UsageEventNames.AutomationFinished, UsageProps.AutomationOutcome, UsageProps.ChainDepth)
            .ShouldBe(("automation.finished", "automation_outcome", "chain_depth"));
    }

    // SHIP-2932's events (C5), pinned so the two tools and the docs' event table agree on the wire names.
    [Test]
    public void VideoRemovalNames_ShouldBePinned()
    {
        (UsageEventNames.ItemVideoDeleteCalled, UsageEventNames.ItemVideoVisibilityCalled, UsageEventNames.ItemVideoYouTubeDeleted, UsageEventNames.ItemVideoYouTubeVisibilityChanged)
            .ShouldBe(("item_video.delete_called", "item_video.visibility_called", "item_video.youtube_deleted", "item_video.youtube_visibility_changed"));
    }

    [Test]
    public void ScreenIds_WhenChecked_ShouldHoldTheClientRoutes()
    {
        ScreenIds.All.ShouldContain("storiesBacklog");
        ScreenIds.All.ShouldContain("login");
    }
}
