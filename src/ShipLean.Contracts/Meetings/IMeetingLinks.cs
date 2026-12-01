namespace ShipLean.Contracts.Meetings;

// The meetings linked to a work item, from either end of a link.
public interface IMeetingLinks
{
    // Newest meeting first. Archived links are left out. Never carries a transcript.
    Task<IReadOnlyList<LinkedMeetingDto>> LinkedToAsync(Guid workItemId, CancellationToken cancellationToken = default);
}
