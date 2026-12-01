using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

public sealed partial class MeetingStore
{
    public Task<MeetingDto> GetAsync(string key, bool includeTranscript, CancellationToken cancellationToken = default)
        => ReadDtoAsync(key, includeTranscript, cancellationToken);
}
