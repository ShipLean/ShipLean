using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

public sealed partial class MeetingStore
{
    // TODO: check the revision, write the changed fields and a revision in one transaction, overwrite the transcript and summary, and return the stored meeting; for now this answers the current meeting without writing.
    public Task<MeetingDto> UpdateAsync(string key, UpdateMeetingRequest request, CancellationToken cancellationToken = default)
        => ReadDtoAsync(key, false, cancellationToken);
}
