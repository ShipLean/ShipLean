using ShipLean.Contracts;
using ShipLean.Contracts.Findings;
using ShipLean.Contracts.Findings.Names;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsNamesReader(IProjectAccess access, IFindingsGate gate) : IFindingsNames
{
    // TODO: sample names; the names in the finding_name table replace them.
    private static readonly IReadOnlyList<FindingsNameDto> Sample = [new("mcp", "create_deck"), new("web", "deck.created")];

    public async Task<IReadOnlyList<FindingsNameDto>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        return Sample;
    }
}
