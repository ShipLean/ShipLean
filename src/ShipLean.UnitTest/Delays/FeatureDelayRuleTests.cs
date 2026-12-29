using ShipLean.Application.Features.Timeline.Delays;

namespace ShipLean.UnitTest.Delays;

[TestFixture]
public class FeatureDelayRuleTests
{
    [Test]
    public void IsDelay_WhenExactlyAQuarterAndTwoHours_ShouldBeTrue()
    {
        FeatureDelayRule.IsDelay(2, 8).ShouldBeTrue();
    }

    [Test]
    public void IsDelay_WhenAQuarterButUnderTwoHours_ShouldBeFalse()
    {
        FeatureDelayRule.IsDelay(1.99, 7.96).ShouldBeFalse();
    }

    [Test]
    public void IsDelay_WhenLongButUnderAQuarter_ShouldBeFalse()
    {
        FeatureDelayRule.IsDelay(24, 100).ShouldBeFalse();
    }

    [Test]
    public void IsDelay_WhenNoBuildTime_ShouldBeFalse()
    {
        FeatureDelayRule.IsDelay(5, 0).ShouldBeFalse();
    }

    [Test]
    public void IsDelay_WhenSprintSixMergeWaitsAreAddedUp_ShouldBeTrue()
    {
        FeatureDelayRule.IsDelay(4.6 + 6.1, 25).ShouldBeTrue();
        FeatureDelayRule.IsDelay(4.6, 25).ShouldBeFalse();
        FeatureDelayRule.IsDelay(6.1, 25).ShouldBeFalse();
    }
}
