namespace ShipLean.Contracts.Meetings;

// The one writer and reader of meetings. Callers check IProjectAccess and IMeetingsGate first; this trusts them.
public interface IMeetingStore
{
    // Stores the meeting with no links and matches its attendee names. Throws Validation for a blank title, Conflict for an external ID
    // another meeting of the project has.
    Task<AddMeetingResultDto> AddAsync(Guid projectId, AddMeetingRequest request, CancellationToken cancellationToken = default);

    // Throws NotFound for an unknown key or one that is not a meeting. The transcript is read only when includeTranscript.
    Task<MeetingDto> GetAsync(string key, bool includeTranscript, CancellationToken cancellationToken = default);

    // Newest first.
    Task<MeetingListDto> ListAsync(Guid projectId, MeetingFilter filter, CancellationToken cancellationToken = default);

    // Throws NotFound, Conflict (stale revision, an external ID another meeting has), Validation (a position that is not an attendee, a member outside the project).
    Task<MeetingDto> UpdateAsync(string key, UpdateMeetingRequest request, CancellationToken cancellationToken = default);
}
