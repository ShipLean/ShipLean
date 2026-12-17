using ShipLean.Contracts.Design;
using Shouldly;

namespace ShipLean.UnitTest.Design;

[TestFixture]
public class MockupScreensTests
{
    [Test]
    public void MockupScreens_WhenGivenEachCase_ShouldPair()
    {
        var cases = DesignCases.Read("mockup-pairing-cases.json");

        var actual = cases.Select(c => Describe(MockupScreens.Pair(c!["names"]!.AsArray().Select((n, i) => Picture(i, (string)n!))))).ToList();
        var expected = cases.Select(c => c!["screens"]!.AsArray().Select(s => $"{(string)s!["name"]!}|{(string)s["light"]!}|{(string?)s["dark"]}").ToList()).ToList();

        cases.Count.ShouldBeGreaterThanOrEqualTo(7);
        actual.ShouldBe(expected);
    }

    [Test]
    public void Pair_WhenTwoLightsShareAPartner_ShouldPairOnlyOneAndKeepTheOtherSingle()
    {
        var screens = MockupScreens.Pair([Picture(0, "a-light.png"), Picture(1, "A-LIGHT.png"), Picture(2, "a-dark.png")]);

        Describe(screens).ShouldBe(["a-light.png|a-light.png|a-dark.png", "A-LIGHT.png|A-LIGHT.png|"]);
    }

    [Test]
    public void Pair_WhenGivenNothing_ShouldReturnNoScreens()
    {
        MockupScreens.Pair([]).ShouldBeEmpty();
    }

    private static List<string> Describe(IReadOnlyList<MockupScreenDto> screens)
        => screens.Select(s => $"{s.Name}|{s.Light.Name}|{s.Dark?.Name}").ToList();

    private static MockupPictureDto Picture(int index, string name)
    {
        var id = new Guid(index + 1, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1]);
        return new MockupPictureDto(id, name, $"/api/attachments/{id}/content");
    }
}
