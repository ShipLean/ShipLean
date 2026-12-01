using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Meetings.Http;

// The four meeting routes on SHIP, which has Meetings on. A member gets in; anyone else gets not_found before the Meetings gate is asked.
public sealed class MeetingsSweepRows : IAccessSweepRows
{
    private const string AddBody = """{"title":"Sweep","startedAt":"2026-10-19T09:10:00+00:00"}""";
    private const string PatchBody = """{"revision":1}""";

    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", "api/projects/{projectId:guid}/meetings", ProjectRole.Member),
        new("POST", "api/projects/{projectId:guid}/meetings", ProjectRole.Member, Body: AddBody),
        new("GET", "api/meetings/{key}", ProjectRole.Member, Url: "api/meetings/SHIP-88"),
        new("PATCH", "api/meetings/{key}", ProjectRole.Member, Body: PatchBody, Url: "api/meetings/SHIP-88"),
    ];
}
