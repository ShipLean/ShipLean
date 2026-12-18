using ShipLean.Contracts.Design;
using ShipLean.TestSupport;
using Shouldly;

namespace ShipLean.UnitTest.Design.Engine;

[TestFixture]
public class ShipLeanDesignSystemTests
{
    [Test]
    public void Rate_WhenGivenThisRepositorysDesignFolder_ShouldPassDs1AndFail21BecauseTheLockupsHoldLiveText()
    {
        var client = Path.Combine(RepoPaths.Root, "src", "ShipLean.Client", "src");
        var reading = DesignTestRepo.FromFolder(RepoPaths.Root, Path.Combine(RepoPaths.Root, "design"), Path.Combine(client, "pages", "screenshots"))
            .Set("AGENTS.md", File.ReadAllText(Path.Combine(RepoPaths.Root, "AGENTS.md")))
            .Set("src/ShipLean.Client/src/index.css", File.ReadAllText(Path.Combine(client, "index.css")))
            .Rate();

        var ds1 = reading.Checks.Where(c => c.Id.StartsWith("1.")).ToList();
        ds1.Where(c => c.State != DesignCheckState.Pass).Select(c => $"{c.Id}: {c.Found}").ShouldBeEmpty();
        var logo = reading.Checks.Single(c => c.Id == "2.1");
        logo.State.ShouldBe(DesignCheckState.Fail);
        logo.Found.ShouldContain("live text");
        reading.Tier.ShouldBe(1);
    }
}
