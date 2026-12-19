using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Agents.Rendering;

// A design session's `created` body against agent-relay's golden for it (Fixtures/agent-created-design.json, copied from the relay's
// AgentRelay.WebApi.Tests/Fixtures). The relay's design tests run on that file, so if ShipLean's body drifts from it (a field renamed, retyped or
// dropped) the relay would read something else than its tests do. Copy the relay's file again when it changes; the relay's parser is
// AgentSessionEvent.Parse. The exact golden ShipLean owns is agent-session-created-design.json beside it (see the test below).
public sealed class AgentContextDesignRelayFixtureTests
{
    private static readonly string FixtureDirectory = Path.Combine(RepoPaths.Root, "src", "ShipLean.UnitTest", "Agents", "Rendering", "Fixtures");

    // The fields AgentSessionEvent.Parse reads from a `created` body (the relay also needs webhookTimestamp, which the delivery adds when it signs).
    private static readonly string[] ReadByRelay =
    [
        "action", "shipleanMode", "agentSession.id", "agentSession.issue.id", "agentSession.issue.identifier", "agentSession.creator.email", "guidance", "promptContext",
    ];

    private static JsonObject Rendered() => AgentContextRenderer.RenderCreated(AgentContextSamples.Full() with { Mode = AgentSessionMode.Design, Guidance = "START TEXT" });

    private static JsonObject Golden() => JsonNode.Parse(File.ReadAllText(Path.Combine(FixtureDirectory, "agent-created-design.json")))!.AsObject();

    [Test]
    public void PromptCreated_WhenDesignMode_ShouldCarryTheFieldsTheRelayReadsAsItsFixtureDoes()
    {
        var rendered = Rendered();
        var golden = Golden();

        foreach (var path in ReadByRelay)
        {
            Kind(rendered, path).ShouldBe(Kind(golden, path), path);
        }

        rendered["action"]!.GetValue<string>().ShouldBe(golden["action"]!.GetValue<string>());
        rendered["shipleanMode"]!.GetValue<string>().ShouldBe(golden["shipleanMode"]!.GetValue<string>());
        rendered.ContainsKey("shipleanRepository").ShouldBe(golden.ContainsKey("shipleanRepository"));
    }

    // ShipLean owns this exact golden of the design `created` body (Fixtures/agent-session-created-design.json; rewrite with UPDATE_GOLDEN=1).
    // agent-relay keeps a copy as AgentRelay.WebApi.Tests/Fixtures/agent-created-design.json: the relay should sync that file from this path on
    // ShipLean main (src/ShipLean.UnitTest/Agents/Rendering/Fixtures/agent-session-created-design.json) instead of keeping its own edits.
    [Test]
    public void PromptCreated_WhenDesignMode_ShouldMatchTheExactGolden()
    {
        var body = Rendered();

        GoldenFor("agent-session-created-design", body).ShouldBe(AgentContextRenderer.ToJson(body) + "\n");
    }

    // Run with UPDATE_GOLDEN=1 to rewrite the fixture.
    private static string GoldenFor(string name, JsonObject body)
    {
        var path = Path.Combine(FixtureDirectory, name + ".json");
        if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(path, AgentContextRenderer.ToJson(body) + "\n");
        }
        return File.ReadAllText(path);
    }

    [Test]
    public void PromptCreated_WhenDesignMode_ShouldHaveEveryFieldOfTheRelaysFixtureWithTheSameKind()
    {
        var rendered = Rendered();

        var missing = Paths(Golden()).Where(p => Kind(rendered, p.Key) != p.Value).Select(p => p.Key).ToList();

        missing.ShouldBeEmpty();
    }

    // Every object property of the document by dotted path, with its JSON kind; arrays and scalars are leaves.
    private static Dictionary<string, JsonValueKind> Paths(JsonObject node, string prefix = "")
    {
        var found = new Dictionary<string, JsonValueKind>();
        foreach (var (name, value) in node)
        {
            var path = prefix + name;
            found[path] = KindOf(value);
            if (value is JsonObject child)
            {
                foreach (var (inner, kind) in Paths(child, path + "."))
                {
                    found[inner] = kind;
                }
            }
        }

        return found;
    }

    private static JsonValueKind? Kind(JsonObject root, string path)
    {
        JsonNode? node = root;
        foreach (var name in path.Split('.'))
        {
            if (node is not JsonObject obj || !obj.TryGetPropertyValue(name, out node))
            {
                return null;
            }
        }

        return KindOf(node);
    }

    private static JsonValueKind KindOf(JsonNode? node) => node switch
    {
        null => JsonValueKind.Null,
        JsonObject => JsonValueKind.Object,
        JsonArray => JsonValueKind.Array,
        _ => node.GetValueKind(),
    };
}
