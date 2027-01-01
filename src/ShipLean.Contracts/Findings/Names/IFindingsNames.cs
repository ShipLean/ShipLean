namespace ShipLean.Contracts.Findings.Names;

// The names a project has received, by source and then name. Checks membership, then the Findings switch, then reads.
public interface IFindingsNames
{
    Task<IReadOnlyList<FindingsNameDto>> ListAsync(Guid projectId, CancellationToken cancellationToken);
}
