using ShipLean.Contracts.Design;
using ShipLean.Contracts.Refs;
using Shouldly;

namespace ShipLean.UnitTest.Design;

[TestFixture]
public class MockupLabelsTests
{
    [TestCase(StateCategory.Proposed, MockupLabel.Proposed)]
    [TestCase(StateCategory.InProgress, MockupLabel.InProgress)]
    [TestCase(StateCategory.Resolved, MockupLabel.InProgress)]
    [TestCase(StateCategory.Completed, MockupLabel.Shipped)]
    [TestCase(StateCategory.Removed, MockupLabel.Dropped)]
    public void MockupLabels_WhenGivenEachCategory_ShouldMap(StateCategory category, MockupLabel expected)
    {
        MockupLabels.Of(category).ShouldBe(expected);
    }

    [Test]
    public void Of_WhenCategoryIsUnknown_ShouldThrow()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => MockupLabels.Of((StateCategory)99));
    }
}
