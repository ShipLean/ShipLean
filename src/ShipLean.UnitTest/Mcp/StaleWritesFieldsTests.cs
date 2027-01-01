using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Features.Mcp.Writes;

namespace ShipLean.UnitTest.Mcp;

// A field missing from the list would let a stale write replace another person's change to it without a conflict.
[TestFixture]
public class StaleWritesFieldsTests
{
    private static readonly FeatureMeasure Measure = new("Demos watched", "2 a week", "5 a week", "31 Jan 2027", "the analytics dashboard", null);

    [Test]
    public void Fields_WhenTheMeasureIsSetOrCleared_ShouldNameIt()
    {
        StaleWrites.Fields(new WorkItemChanges { Measure = new FieldSet<FeatureMeasure?>(Measure) }).ShouldBe([FieldIds.Measure]);
        StaleWrites.Fields(new WorkItemChanges { Measure = new FieldSet<FeatureMeasure?>(null) }).ShouldBe([FieldIds.Measure]);
    }

    [Test]
    public void Fields_WhenTheMeasureIsLeftAlone_ShouldNotNameIt()
    {
        StaleWrites.Fields(new WorkItemChanges { Goal = new FieldSet<string>("Checkout in two taps") }).ShouldBe([FieldIds.Goal]);
    }
}
