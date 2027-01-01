using ShipLean.Application.Features.Findings.View;

namespace ShipLean.UnitTest.Findings;

// The Findings page's words and numbers (K6).
[TestFixture]
public class FindingsLabelTests
{
    [TestCase(412, 301, "+37%")]
    [TestCase(88, 97, "−9%")]
    [TestCase(201, 200, "+1%")]
    [TestCase(199, 200, "−1%")]
    [TestCase(1001, 1000, "0%")]
    [TestCase(999, 1000, "0%")]
    [TestCase(5, 5, "0%")]
    [TestCase(3, 0, "New")]
    [TestCase(0, 7, "−100%")]
    [TestCase(2500, 100, "+2,400%")]
    public void Change_WhenComparingTwoPeriods_ShouldRoundHalfAwayFromZero(int uses, int before, string expected)
    {
        var label = FindingsLabels.Change(uses, before);

        label.ShouldBe(expected);
    }

    [TestCase(19, 84, "19 (23%)", "19 people (23%)")]
    [TestCase(1, 200, "1 (1%)", "1 person (1%)")]
    [TestCase(1204, 1204, "1,204 (100%)", "1,204 people (100%)")]
    [TestCase(0, 84, "–", null)]
    public void People_WhenSharedWithTheActivePeople_ShouldWriteBothForms(int people, int active, string expected, string? expectedLong)
    {
        var labels = (FindingsLabels.People(people, active), FindingsLabels.PeopleLong(people, active));

        labels.ShouldBe((expected, expectedLong));
    }

    [Test]
    public void People_WhenThereAreNoActivePeople_ShouldSayZeroPercent()
    {
        var labels = (FindingsLabels.People(1, 0), FindingsLabels.PeopleLong(1, 0));

        labels.ShouldBe(("1 (0%)", "1 person (0%)"));
    }

    [TestCase(0, null)]
    [TestCase(1, "1 active person")]
    [TestCase(1204, "1,204 active people")]
    public void ActivePeople_WhenCounted_ShouldSayHowMany(int people, string? expected)
    {
        var label = FindingsLabels.ActivePeople(people);

        label.ShouldBe(expected);
    }

    [TestCase(0, null, "no installations")]
    [TestCase(1, null, "1 installation")]
    [TestCase(3, null, "all 3 installations")]
    [TestCase(3, "slides.example.org", "slides.example.org")]
    public void Installations_WhenCountedOrChosen_ShouldSayWhich(int count, string? chosen, string expected)
    {
        var label = FindingsLabels.Installations(count, chosen);

        label.ShouldBe(expected);
    }

    [TestCase(200, 340, "200 of 340 names")]
    [TestCase(200, 1204, "200 of 1,204 names")]
    [TestCase(200, 200, null)]
    public void NamesNote_WhenRowsWereCut_ShouldSayHowMany(int shown, int total, string? expected)
    {
        var note = FindingsLabels.NamesNote(shown, total);

        note.ShouldBe(expected);
    }

    [TestCase(1, "1 tool call in the same 28 days")]
    [TestCase(1204, "1,204 tool calls in the same 28 days")]
    public void AgentsTotal_WhenCounted_ShouldSayHowMany(int calls, string expected)
    {
        var label = FindingsLabels.AgentsTotal(calls);

        label.ShouldBe(expected);
    }

    [TestCase(132, 391, 33.8)]
    [TestCase(1, 2000, 0.1)]
    [TestCase(391, 391, 100.0)]
    public void BarPercent_WhenAgainstTheLargestRow_ShouldKeepOneDecimal(int calls, int largest, double expected)
    {
        var percent = FindingsLabels.BarPercent(calls, largest);

        percent.ShouldBe(expected);
    }
}
