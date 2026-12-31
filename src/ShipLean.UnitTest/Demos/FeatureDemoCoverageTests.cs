using ShipLean.Contracts.Demos;

namespace ShipLean.UnitTest.Demos;

[TestFixture]
public class FeatureDemoCoverageTests
{
    private static readonly Guid Root = Id(1);

    private static Guid Id(int number) => Guid.Parse($"00000000-0000-4000-8000-{number:D12}");

    private static FeatureDemoCandidate Feature(int number, int? parent, string order, bool removed = false)
        => new(Id(number), parent is { } p ? Id(p) : null, $"SHIP-{number}", $"Feature {number}", order, removed);

    [Test]
    public void Coverage_WhenFeaturesAreNested_ShouldOrderThemAndLeaveOutRemoved()
    {
        // "B" sorts before "a" in the backlog's ordinal order. 5 is Removed, its child 6 is not. 7 is under another Feature.
        FeatureDemoCandidate[] features =
        [
            Feature(8, 1, "c"), Feature(2, 1, "a"), Feature(3, 1, "B"), Feature(4, 2, "a"), Feature(5, 1, "b", removed: true),
            Feature(6, 5, "a"), Feature(7, 9, "a"), Feature(9, null, "A"), Feature(1, 20, "z"),
        ];

        var covered = FeatureDemoCoverage.Of(Root, features);

        covered.Parts.Select(part => part.Key).ShouldBe(["SHIP-1", "SHIP-3", "SHIP-2", "SHIP-4", "SHIP-6", "SHIP-8"]);
        covered.Omitted.ShouldBeEmpty();
    }

    [Test]
    public void Coverage_WhenThereAreMoreThanForty_ShouldListTheRest()
    {
        var features = Enumerable.Range(1, 42).Select(number => Feature(number, number == 1 ? null : 1, $"{number:D3}")).ToList();

        var covered = FeatureDemoCoverage.Of(Root, features);

        covered.Parts.Select(part => part.Key).ShouldBe(Enumerable.Range(1, 40).Select(number => $"SHIP-{number}"));
        covered.Omitted.ShouldBe([new FeatureDemoOmittedFeature("SHIP-41", "Feature 41"), new FeatureDemoOmittedFeature("SHIP-42", "Feature 42")]);
    }
}
