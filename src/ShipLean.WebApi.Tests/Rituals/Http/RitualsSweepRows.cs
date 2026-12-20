using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Rituals.Http;

// The fourteen ritual routes on SHIP, which has Rituals on, for its seeded ritual RitualNightly and its run RitualRunMissed. A member gets in
// to the reads and is refused the rest; anyone else gets not_found before the gate is asked. A row passes access whatever the answer after it
// (the allowed leg refuses only 401, 403, 404 and 5xx), so it holds when real reads replace the temporary ones.
public sealed class RitualsSweepRows : IAccessSweepRows
{
    private const string ScheduleBody = """{"schedule":{"kind":"daysOfWeek","time":"02:00","days":[1,2,3,4,5],"dayOfMonth":null,"everyHours":null,"cron":null}}""";
    private const string PutBody = """{"name":"Sweep ritual","prompt":"Check the packages.","schedule":{"kind":"everyDay","time":"02:00","days":null,"dayOfMonth":null,"everyHours":null,"cron":null},"connectionId":null,"enabled":false}""";
    private const string EnabledBody = """{"enabled":false}""";
    private const string ReplyBody = """{"text":"Yes, 3.2 is released."}""";

    private static readonly string Ritual = $"api/projects/{SeedIds.Projects.Ship}/rituals/{SeedIds.Rituals.RitualNightly}";
    private static readonly string Run = $"{Ritual}/runs/{SeedIds.Rituals.RitualRunMissed}";

    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", "api/projects/{projectId:guid}/rituals", ProjectRole.Member),
        new("GET", "api/projects/{projectId:guid}/rituals/mark", ProjectRole.Member),
        new("GET", "api/projects/{projectId:guid}/rituals/form", ProjectRole.Admin),
        new("POST", "api/projects/{projectId:guid}/rituals/schedule-preview", ProjectRole.Admin, Body: ScheduleBody),
        new("POST", "api/projects/{projectId:guid}/rituals", ProjectRole.Admin, Body: PutBody),
        new("GET", "api/projects/{projectId:guid}/rituals/{ritualId:guid}", ProjectRole.Member, Url: Ritual),
        new("PUT", "api/projects/{projectId:guid}/rituals/{ritualId:guid}", ProjectRole.Admin, Body: PutBody, Url: Ritual),
        new("PUT", "api/projects/{projectId:guid}/rituals/{ritualId:guid}/enabled", ProjectRole.Admin, Body: EnabledBody, Url: $"{Ritual}/enabled"),
        new("POST", "api/projects/{projectId:guid}/rituals/{ritualId:guid}/run-now", ProjectRole.Admin, Url: $"{Ritual}/run-now"),
        new("GET", "api/projects/{projectId:guid}/rituals/{ritualId:guid}/runs", ProjectRole.Member, Url: $"{Ritual}/runs"),
        new("GET", "api/projects/{projectId:guid}/rituals/{ritualId:guid}/runs/{runId:guid}", ProjectRole.Member, Url: Run),
        new("POST", "api/projects/{projectId:guid}/rituals/{ritualId:guid}/runs/{runId:guid}/seen", ProjectRole.Admin, Url: $"{Run}/seen"),
        new("POST", "api/projects/{projectId:guid}/rituals/{ritualId:guid}/runs/{runId:guid}/reply", ProjectRole.Admin, Body: ReplyBody, Url: $"{Run}/reply"),
        new("POST", "api/projects/{projectId:guid}/rituals/{ritualId:guid}/runs/{runId:guid}/stop", ProjectRole.Admin, Url: $"{Run}/stop"),
    ];
}
