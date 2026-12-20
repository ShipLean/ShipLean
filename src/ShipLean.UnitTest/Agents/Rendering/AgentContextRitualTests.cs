using System.Text.Json.Nodes;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Agents.Rendering;

// C7: a ritual session's `created` and `prompted` bodies are exactly the golden files in DtoFixtures/rituals, which agent-relay keeps copies of.
public sealed class AgentContextRitualTests
{
    private const string RitualId = "0193e000-0000-7000-8000-000000000002";
    private const string RunId = "0193e000-0000-7000-8000-000000000102";
    private static readonly DateTimeOffset Started = new(2026, 12, 20, 19, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Replied = new(2026, 12, 20, 19, 20, 0, TimeSpan.Zero);

    private static JsonObject Golden(string name)
        => JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "rituals", name + ".json")))!.AsObject();

    private static AgentRitualInput Ritual(DateTimeOffset? scheduledFor, string name = "Nightly dependency check") => new(
        RitualId, name, "SHIP", RunId, scheduledFor,
        $"https://shiplean.example.com/p/SHIP/rituals/{RitualId}?run={RunId}");

    private static AgentContextInput Input(AgentRitualInput ritual, string? guidance) => new(
        "1e3f5a7c-9d02-4b46-8e68-0a2c4e6f8b19",
        "c7e9a1b3-5d24-4f68-9a0c-2e4b6d8f0a21",
        Started,
        new AgentUserInput("3f2a6c1e-8d41-4b7a-9a52-0c6d1e7b4f10", "Priya Shah", "priya@example.com"),
        new AgentProjectInput("a1c4e7f0-2b36-4d58-9e71-6f0b3d8c5a24", "SHIP", "ShipLean"),
        new AgentRepositoryInput("https://github.com/ShipLean/ShipLean", "main"),
        null, null, null, [], null,
        Guidance: guidance,
        Mode: AgentSessionMode.Ritual,
        Ritual: ritual);

    private static AgentPromptInput Reply() => new(
        "f1a3c5e7-9b24-4d68-8a0c-4e6b8d0f2a15",
        new AgentUserInput("7b9d0e24-5c13-4f68-8e0a-2a4d9c6b1e33", "Sam Rivera", "sam@example.com"),
        Replied,
        "3.2 is released. Compare the docs with it.", null, null);

    [Test]
    public void RenderCreated_WhenRitualMode_ShouldEqualTheGoldenFile()
    {
        var body = AgentContextRenderer.RenderCreated(Input(Ritual(Started), "Check this repository for outdated and vulnerable packages."));

        JsonNode.DeepEquals(body, Golden("agent-created-ritual")).ShouldBeTrue(AgentContextRenderer.ToJson(body));
    }

    [Test]
    public void RenderPrompted_WhenRitualMode_ShouldEqualTheGoldenFile()
    {
        var body = AgentContextRenderer.RenderPrompted(
            Input(Ritual(Started), null), Reply(), AgentSessionStatuses.AwaitingInput, Replied);

        JsonNode.DeepEquals(body, Golden("agent-prompted-ritual")).ShouldBeTrue(AgentContextRenderer.ToJson(body));
    }

    [Test]
    public void RenderCreated_WhenRunNow_ShouldHaveNullScheduledForAndNoScheduledForAttribute()
    {
        var body = AgentContextRenderer.RenderCreated(Input(Ritual(null), "Prompt."));

        body["shipleanRitual"]!["scheduledFor"].ShouldBeNull();
        body["promptContext"]!.GetValue<string>().ShouldBe("<ritual project=\"SHIP\" name=\"Nightly dependency check\" />");
    }

    [Test]
    public void RenderCreated_WhenTheNameHasMarkup_ShouldEscapeItInThePromptContextOnly()
    {
        var body = AgentContextRenderer.RenderCreated(Input(Ritual(Started, "Tom & \"Jerry\" <b>"), "Prompt."));

        body["promptContext"]!.GetValue<string>().ShouldContain("name=\"Tom &amp; &quot;Jerry&quot; &lt;b&gt;\"");
        body["shipleanRitual"]!["name"]!.GetValue<string>().ShouldBe("Tom & \"Jerry\" <b>");
    }

    [Test]
    public void RenderPrompted_WhenNotRitualMode_ShouldCarryNoShipleanMode()
    {
        var body = AgentContextRenderer.RenderPrompted(AgentContextSamples.Full(), Reply());

        body.ContainsKey("shipleanMode").ShouldBeFalse();
    }
}
