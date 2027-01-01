namespace ShipLean.Contracts.Findings;

// The Findings page (K6). Checks that the caller is a member, then that Findings is on, then reads.
public interface IFindingsView
{
    Task<FindingsViewDto> GetAsync(Guid projectId, FindingsQuery query, CancellationToken cancellationToken);
}
