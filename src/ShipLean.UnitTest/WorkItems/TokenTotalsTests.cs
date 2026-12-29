using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.UnitTest.WorkItems;

[TestFixture]
public class TokenTotalsTests
{
    [Test]
    public void Total_WhenItemsHaveSumsOrNothing_ShouldAddThemAndCountTheMissing()
    {
        var total = TokenTotals.Total([
            new TokenEstimateDto(null, 70, 40, 2, false),
            new TokenEstimateDto(null, null, 0, 3, false),
            new TokenEstimateDto(null, null, 0, 0, false),
        ]);

        total.ShouldBe(new TokenTotalDto(70, 40, 6));
    }

    [Test]
    public void Total_WhenAnItemHasItsOwnEstimate_ShouldShowItAndCountNothingMissing()
    {
        var total = TokenTotals.Total([new TokenEstimateDto(100, 70, 100, 2, false)]);

        total.ShouldBe(new TokenTotalDto(100, 100, 0));
    }

    [Test]
    public void Total_WhenItemsNest_ShouldLeaveOutEveryOneUnderAnother()
    {
        var top = Guid.NewGuid();
        var between = Guid.NewGuid();
        var bottom = Guid.NewGuid();
        var apart = Guid.NewGuid();
        var parents = new Dictionary<Guid, Guid> { [between] = top, [bottom] = between };
        var hundred = new TokenEstimateDto(100, null, 100, 0, false);

        var total = TokenTotals.Total(
            [(bottom, hundred), (top, hundred), (apart, hundred)], id => parents.TryGetValue(id, out var parent) ? parent : null);

        total.ShouldBe(new TokenTotalDto(200, 200, 0));
    }
}
