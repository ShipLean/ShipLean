using ShipLean.Application.Features.Findings.Intake;
using ShipLean.Contracts.Findings;

namespace ShipLean.UnitTest.Findings.Intake;

public class FindingsAgentNameTests
{
    [TestCase("claude-code/2.1.0 (cli)", null, null, "Claude Code")]
    [TestCase(null, "codex_cli_rs", null, "Codex CLI")]
    [TestCase(null, null, "codex-cli/0.9", "Codex CLI")]
    [TestCase("Cursor-vscode 1.0", null, null, "Cursor")]
    [TestCase("my-agent", null, "claude-code/2.1.0", "my-agent")]
    [TestCase(null, "cursor", "claude-code", "Cursor")]
    [TestCase("", "  ", "python-httpx/0.27", "python-httpx")]
    [TestCase("Some Client 1.2.3", null, null, "Some Client")]
    [TestCase("helper-v2.0-beta", null, null, "helper")]
    [TestCase("agent-007", null, null, "agent-007")]
    [TestCase("<b>bad@name!</b>", null, null, "bbadname")]
    [TestCase("@@@", null, null, "Unknown")]
    [TestCase(null, null, null, "Unknown")]
    public void From_WhenAnAgentNamesItself_ShouldGiveItsName(string? clientInfo, string? originator, string? userAgent, string name)
    {
        FindingsAgentName.From(new FindingsEventAgentDto(clientInfo, originator, userAgent)).ShouldBe(name);
    }

    [Test]
    public void From_WhenTheNameIsLong_ShouldCutItTo60()
    {
        FindingsAgentName.From(new FindingsEventAgentDto(new string('a', 5000), null, null)).ShouldBe(new string('a', 60));
    }

    [Test]
    public void From_WhenThereIsNoAgent_ShouldBeUnknown()
    {
        FindingsAgentName.From(null).ShouldBe("Unknown");
    }
}
