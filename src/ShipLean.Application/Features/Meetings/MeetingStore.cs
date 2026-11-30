using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Meetings;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Meetings;

// The one writer and reader of meetings. Reads are in MeetingStore.Read.cs; callers check IProjectAccess and IMeetingsGate first.
public sealed partial class MeetingStore(
    NpgsqlDataSource dataSource, IViewerZone viewerZone, IAttendeeMatcher matcher, ICurrentUser currentUser, ICurrentAgent currentAgent, IUsageEvents usage, TimeProvider time) : IMeetingStore
{
}
