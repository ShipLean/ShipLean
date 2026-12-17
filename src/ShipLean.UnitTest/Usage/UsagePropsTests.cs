using ShipLean.Contracts.Usage;

namespace ShipLean.UnitTest.Usage;

// Pins the extra property catalogue: a new key is a contract change (docs/analytics.md), so this list changes with it.
[TestFixture]
public class UsagePropsTests
{
    [Test]
    public void All_ShouldBeTheExtraPropertyCatalogue()
    {
        UsageProps.All.Order(StringComparer.Ordinal).ShouldBe(
            [
                "agent_name", "answer_kind", "attachment_kind", "board", "column", "count", "direction", "enabled", "end_reason", "from", "health", "input", "item_type",
                "level", "method", "mode", "period", "playlist", "prompt", "provider", "reason", "screen", "screen_mockup", "sheet", "thumbnail", "trigger", "view", "viewport", "wait_seconds", "zone_source"
            ]);
    }
}
