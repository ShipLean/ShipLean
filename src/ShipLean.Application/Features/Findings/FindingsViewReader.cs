using ShipLean.Contracts;
using ShipLean.Contracts.Findings;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsViewReader(IProjectAccess access, IFindingsGate gate) : IFindingsView
{
    public async Task<FindingsViewDto> GetAsync(Guid projectId, FindingsQuery query, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        return Sample();
    }

    // TODO: sample data whatever the project and installation; replace with the query over finding, finding_name and
    // finding_installation that builds K6.
    private static FindingsViewDto Sample() => new(
        "Notes App",
        "Last 28 days, compared with the 28 before",
        "all 3 installations",
        "84 active people",
        Installation: null,
        Empty: false,
        [
            new("notes.example.com", "notes.example.com"),
            new("notes.example.org", "notes.example.org"),
            new("team.example.net", "team.example.net, new this week"),
        ],
        [
            Tool("check_note", "19 (23%)", "19 people (23%)", "412", "301", "+37%"),
            Web("notes.edited", "40 (48%)", "40 people (48%)", "210", "205", "+2%"),
            Web("note.created", "47 (56%)", "47 people (56%)", "140", "112", "+25%"),
            Tool("create_note", "14 (17%)", "14 people (17%)", "96", "78", "+23%"),
            Web("note.exported", "31 (37%)", "31 people (37%)", "88", "97", "−9%"),
            Tool("set_notes", "9 (11%)", "9 people (11%)", "61", "60", "+2%"),
            Web("note.opened", "11 (13%)", "11 people (13%)", "34", "14", "+143%"),
            Tool("open_note", "3 (4%)", "3 people (4%)", "6", "5", "+20%"),
        ],
        NamesNote: null,
        new FindingsViewAgentsDto("575 tool calls in the same 28 days",
        [
            new("Claude Code", "391 (68%)", 100.0),
            new("Codex CLI", "132 (23%)", 33.8),
            new("Cursor", "40 (7%)", 10.2),
            new("Unknown", "12 (2%)", 3.1),
        ]));

    private static FindingsViewNameDto Web(string name, string people, string peopleLong, string uses, string before, string change)
        => new(name, "web", "Web", people, peopleLong, uses, before, change);

    private static FindingsViewNameDto Tool(string name, string people, string peopleLong, string uses, string before, string change)
        => new(name, "mcp", "MCP tool", people, peopleLong, uses, before, change);
}
