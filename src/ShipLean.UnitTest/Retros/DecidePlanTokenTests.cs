using System.Text.Json;
using ShipLean.Contracts.Retros.Decide;

namespace ShipLean.UnitTest.Retros;

// A decide_retro_actions plan token outlives a deploy by minutes, so a plan sealed without the newer fields has to open.
[TestFixture]
public class DecidePlanTokenTests
{
    [Test]
    public void DecidePlan_WhenJsonHasNoNewFields_ShouldReadAsNull()
    {
        const string json = """
            {"Scope":{"FeatureId":null,"SprintId":null,"From":"2026-01-05","To":"2026-01-18"},
             "Actions":[{"Title":"Run it first","FixType":0,"PointIds":["00000011-0000-4000-8001-000000000001"],"Theme":null,"Existing":null}],
             "NotNeeded":[],"Themes":[],"Merges":[]}
            """;

        var plan = JsonSerializer.Deserialize<DecidePlan>(json)!;

        plan.Actions.ShouldHaveSingleItem().Body.ShouldBeNull();
        plan.ActionsProjectId.ShouldBeNull();
    }
}
