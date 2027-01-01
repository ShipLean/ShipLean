using ShipLean.Contracts;
using ShipLean.Contracts.Findings;
using ShipLean.Contracts.Findings.Report;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsReportReader(IProjectAccess access, IFindingsGate gate) : IFindingsReport
{
    // TODO: sample counts whatever the query asks; the query over the finding table replaces it.
    private static readonly FindingsReportDto Sample = new(
        "SW", "SlideWorks", 28, null, 84,
        [
            new FindingsReportNameDto("deck.created", "web", 47, 140, 112, null),
            new FindingsReportNameDto("create_deck", "mcp", 14, 96, 78, 1152),
        ],
        new FindingsTogetherDto(58, 69, 236, 190, 24),
        null,
        "https://…/p/SW/findings");

    public async Task<FindingsReportDto> GetAsync(Guid projectId, FindingsReportQuery query, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        return Sample;
    }
}
