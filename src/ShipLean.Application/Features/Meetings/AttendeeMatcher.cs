using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

public sealed class AttendeeMatcher : IAttendeeMatcher
{
    // TODO: match each name to exactly one project member by display name, first name or email; for now every name stays text.
    public Task<IReadOnlyList<AttendeeMatchDto>> MatchAsync(Guid projectId, IReadOnlyList<string> names, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<AttendeeMatchDto>>([.. names.Select(n => new AttendeeMatchDto(n, false, null, null, 0))]);
}
