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
                "agent_mode", "agent_name", "analytics", "answer_kind", "asset_kind", "attachment_kind", "automation_outcome", "board", "by_uploader", "chain_depth", "column", "connection_type", "count", "direction", "enabled", "end_reason", "from", "has_files", "health", "input", "item_type",
                "level", "method", "mode", "period", "playlist", "prompt", "provider", "reason", "recorded", "resolved_by_agent", "screen", "screen_mockup", "sheet", "sprints_enabled", "thumbnail", "to", "took_in", "trigger", "video_kind", "view", "viewport", "wait_seconds", "zone_source"
            ]);
    }
}
