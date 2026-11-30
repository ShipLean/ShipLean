using ShipLean.TestSupport;
using ShipLean.UnitTest.Harness;

namespace ShipLean.UnitTest.Meetings;

// The four per-task id files of the Meetings screens (listTestIds.ts and its siblings) are not features/<area>/testIds.ts,
// so TestIdPinTests does not pair them; this pins each with its class under TestSupport/TestIds/Meetings/.
[TestFixture]
public class MeetingTestIdsTests
{
    private static readonly string[] Areas = ["List", "View", "Links", "Edit"];

    [Test]
    public void MeetingTestIds_ShouldMatchBetweenClientAndTests()
    {
        var meetings = Path.Combine(RepoPaths.Root, "src", "ShipLean.Client", "src", "features", "meetings");
        var csDirectory = Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "TestIds", "Meetings");
        var pairs = Areas.Select(area => new TestIdPin.Pair(
            "meetings" + area,
            Path.Combine(meetings, char.ToLowerInvariant(area[0]) + area[1..] + "TestIds.ts"),
            Path.Combine(csDirectory, $"Meetings{area}TestIds.cs"),
            $"meetings{area}TestIds",
            $"Meetings{area}TestIds"));

        var problems = pairs.SelectMany(TestIdPin.Compare).ToList();

        problems.ShouldBeEmpty();
    }
}
