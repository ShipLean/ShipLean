using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport;
using Shouldly;

namespace ShipLean.UnitTest.Dtos.Agents;

// The pinned shapes of a connection as an admin writes and reads it, with the Cursor settings and the write-only key: every
// example survives a round trip through its DTO with the API's options.
[TestFixture]
public class AgentConnectionCursorDtoTests
{
    private static readonly JsonSerializerOptions Options = ApiJson.CreateOptions();

    private static JsonObject Fixture(string file) => JsonNode.Parse(File.ReadAllText(
        Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "agents", file)))!.AsObject();

    private static IEnumerable<TestCaseData> Examples()
    {
        foreach (var (file, type) in new[]
        {
            ("agent-connection-cursor.put.json", typeof(AgentConnectionPut)),
            ("agent-connection-cursor.dto.json", typeof(AgentConnectionDto)),
        })
        {
            foreach (var example in Fixture(file))
            {
                yield return new TestCaseData(file, example.Key, type).SetArgDisplayNames(file, example.Key);
            }
        }
    }

    [TestCaseSource(nameof(Examples))]
    public void Example_WhenRoundTripped_ShouldMatchThePinnedFile(string file, string example, Type type)
    {
        var document = Fixture(file)[example]!;

        var dto = document.Deserialize(type, Options);

        dto.ShouldNotBeNull();
        var written = JsonSerializer.SerializeToNode(dto, type, Options);
        JsonNode.DeepEquals(document, written).ShouldBeTrue(written?.ToJsonString());
    }

    [Test]
    public void Settings_WhenOmitted_ShouldDefaultAsTheContractSays()
    {
        var settings = JsonSerializer.Deserialize<CursorConnectionSettings>("{}", Options)!;

        settings.ShouldBe(new CursorConnectionSettings("https://api.cursor.com", CursorAuthModes.ServiceAccount, null, null, null, true, false, 5));
    }

    [Test]
    public void Put_WhenPrinted_ShouldNotShowTheKey()
    {
        var put = Fixture("agent-connection-cursor.put.json")["cursorCloud"].Deserialize<AgentConnectionPut>(Options)!;

        put.ToString().ShouldNotContain(put.ApiKey!);
    }
}
