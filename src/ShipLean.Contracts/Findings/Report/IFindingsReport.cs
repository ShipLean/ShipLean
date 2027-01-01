namespace ShipLean.Contracts.Findings.Report;

// What findings_report answers. Checks membership, then the Findings switch, then reads.
public interface IFindingsReport
{
    Task<FindingsReportDto> GetAsync(Guid projectId, FindingsReportQuery query, CancellationToken cancellationToken);
}
