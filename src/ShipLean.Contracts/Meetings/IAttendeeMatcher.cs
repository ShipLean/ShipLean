namespace ShipLean.Contracts.Meetings;

// Matches names as transcribed to project members by display name, first name or email. Exactly one match is a member; none or
// several stay text. One result per name, in order.
public interface IAttendeeMatcher
{
    Task<IReadOnlyList<AttendeeMatchDto>> MatchAsync(Guid projectId, IReadOnlyList<string> names, CancellationToken cancellationToken = default);
}
