using System.Text.RegularExpressions;
using ShipLean.Contracts.Mcp;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Dtos.Mcp;

// McpOpenUrls builds paths in C#, so each one is checked against the pattern routes.ts declares for the same screen.
[TestFixture]
public class McpOpenUrlsTests
{
    private const string Base = "https://planner.example.com/";
    private static readonly Guid Sprint = Guid.Parse("00000004-0000-4000-8001-000000000019");
    private static readonly Guid Ritual = Guid.Parse("0000000f-0000-4000-8001-000000000001");

    [Test]
    public void McpOpenUrls_ShouldMatchRoutesTs()
    {
        var patterns = RoutePatterns();
        Dictionary<string, string> built = new()
        {
            ["workItem"] = McpOpenUrls.WorkItem(Base, "SHIP", "SHIP-141"),
            ["storiesBoard"] = McpOpenUrls.Board(Base, "SHIP", "stories"),
            ["featuresBoard"] = McpOpenUrls.Board(Base, "SHIP", "features"),
            ["epicsBoard"] = McpOpenUrls.Board(Base, "SHIP", "epics"),
            ["storiesBacklog"] = McpOpenUrls.Backlog(Base, "SHIP", "stories"),
            ["featuresBacklog"] = McpOpenUrls.Backlog(Base, "SHIP", "features"),
            ["epicsBacklog"] = McpOpenUrls.Backlog(Base, "SHIP", "epics"),
            ["sprints"] = McpOpenUrls.Sprints(Base, "SHIP"),
            ["retros"] = McpOpenUrls.Retros(Base, "SHIP"),
            ["sprintBacklog"] = McpOpenUrls.SprintBacklog(Base, "SHIP", Sprint),
            ["taskboard"] = McpOpenUrls.Taskboard(Base, "SHIP", Sprint),
            ["sprintDemo"] = McpOpenUrls.SprintDemo(Base, "SHIP", Sprint),
            ["featureBoard"] = McpOpenUrls.FeatureBoard(Base, "SHIP", "SHIP-141"),
            ["taskBoards"] = McpOpenUrls.TaskBoards(Base, "SHIP"),
            ["featureDemo"] = McpOpenUrls.FeatureDemo(Base, "SHIP", "SHIP-141"),
            ["inspectionMetrics"] = McpOpenUrls.InspectionMetrics(Base, "SHIP"),
            ["waysOfWorking"] = McpOpenUrls.Prompts(Base, "SHIP"),
            ["rituals"] = McpOpenUrls.Rituals(Base, "SHIP"),
            ["ritual"] = McpOpenUrls.Ritual(Base, "SHIP", Ritual),
            ["workItemAttachment"] = McpOpenUrls.WorkItemAttachment(Base, "SHIP", "SHIP-141", Guid.Parse("00000004-0000-4000-8001-000000000020")),
        };
        var values = new Dictionary<string, string>
        {
            [":key"] = "SHIP",
            [":itemKey"] = "SHIP-141",
            [":sprintId"] = Sprint.ToString(),
            [":ritualId"] = Ritual.ToString(),
            [":attachmentId"] = "00000004-0000-4000-8001-000000000020",
        };

        foreach (var (routeId, url) in built)
        {
            var expected = values.Aggregate(patterns[routeId], (path, kv) => path.Replace(kv.Key, kv.Value, StringComparison.Ordinal));
            url.ShouldBe("https://planner.example.com" + expected);
        }
    }

    [Test]
    public void OpenUrls_WhenFeatureDemo_ShouldBeItsPageAddress()
    {
        McpOpenUrls.FeatureDemo(Base, "SHIP", "SHIP-141").ShouldBe("https://planner.example.com/p/SHIP/items/SHIP-141/demo");
    }

    // TODO: pinned here until routes.ts declares the page; then it joins the routes check above.
    [Test]
    public void OpenUrls_WhenFindings_ShouldBeThePageAddress()
    {
        McpOpenUrls.Findings(Base, "SHIP").ShouldBe("https://planner.example.com/p/SHIP/findings");
    }

    [Test]
    public void Prompts_WhenWireKey_ShouldPointAtWaysOfWorking()
    {
        McpOpenUrls.Prompts(Base, "SHIP").ShouldBe("https://planner.example.com/p/SHIP/ways-of-working");
        McpOpenUrls.Prompts(Base, "SHIP", "issueProposal").ShouldBe("https://planner.example.com/p/SHIP/ways-of-working?prompt=issueProposal");
    }

    [Test]
    public void RitualRun_ShouldPointAtTheRitualWithTheRunOpen()
    {
        var ritual = Guid.Parse("0000000f-0000-4000-8001-000000000001");
        var run = Guid.Parse("0000000f-0000-4000-8002-000000000002");
        var pattern = RoutePatterns()["ritual"].Replace(":key", "SHIP", StringComparison.Ordinal).Replace(":ritualId", ritual.ToString(), StringComparison.Ordinal);

        McpOpenUrls.RitualRun(Base, "SHIP", ritual, run).ShouldBe($"https://planner.example.com{pattern}?run={run}");
        Regex.IsMatch(RoutesTs(), @"pattern: '/p/:key/rituals/:ritualId',\s*query: \['run'").ShouldBeTrue();
    }

    [Test]
    public void Planning_ShouldBeTheStoriesBacklogInPlanningMode()
    {
        var patterns = RoutePatterns();

        McpOpenUrls.Planning(Base, "SHIP").ShouldBe("https://planner.example.com" + patterns["storiesBacklog"].Replace(":key", "SHIP", StringComparison.Ordinal) + "?mode=planning");
        RoutesTs().ShouldContain("export const backlogModes = ['list', 'planning', 'tree']");
    }

    [Test]
    public void Backlog_WhenKeyHasUnsafeCharacters_ShouldEscapeIt()
    {
        McpOpenUrls.WorkItem(Base, "A B", "A B-1").ShouldBe("https://planner.example.com/p/A%20B/items/A%20B-1");
    }

    private static string RoutesTs() => File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.Client", "src", "routes.ts"));

    // routeId -> pattern, from the routeDefs table: `  storiesBacklog: {\n    pattern: '/p/:key/backlogs/stories',`.
    private static Dictionary<string, string> RoutePatterns()
        => Regex.Matches(RoutesTs(), @"^\s{2}(\w+): \{\s*pattern: '([^']+)'", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
}
