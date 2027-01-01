using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Findings.Report;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Dtos.Findings;

// DtoFixtures/findings/report.json is the findings_report result as agents read it.
[TestFixture]
public class FindingsReportDtoTests
{
    [Test]
    public void FindingsReportDto_WhenRoundTripped_ShouldMatchTheSample()
    {
        var sample = File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "findings", "report.json"));
        var options = ApiJson.CreateOptions();

        var dto = JsonSerializer.Deserialize<FindingsReportDto>(sample, options).ShouldNotBeNull();

        var written = JsonSerializer.Serialize(dto, options);
        JsonNode.DeepEquals(JsonNode.Parse(written), JsonNode.Parse(sample)).ShouldBeTrue(written);
    }
}
