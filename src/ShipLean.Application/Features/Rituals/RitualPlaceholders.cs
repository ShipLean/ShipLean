using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals;

// TODO: the temporary admin, views and Run now services answer with these values, which are the pinned fixtures in code; each real service replaces its own use.
internal static class RitualPlaceholders
{
    private static readonly Guid Ritual1 = new("0193e000-0000-7000-8000-000000000001");
    private static readonly Guid Ritual2 = new("0193e000-0000-7000-8000-000000000002");
    private static readonly Guid Ritual3 = new("0193e000-0000-7000-8000-000000000003");
    private static readonly Guid Run101 = new("0193e000-0000-7000-8000-000000000101");
    private static readonly Guid Run102 = new("0193e000-0000-7000-8000-000000000102");
    private static readonly Guid Run103 = new("0193e000-0000-7000-8000-000000000103");
    private static readonly Guid Run104 = new("0193e000-0000-7000-8000-000000000104");
    private static readonly Guid Run105 = new("0193e000-0000-7000-8000-000000000105");
    private static readonly Guid Run106 = new("0193e000-0000-7000-8000-000000000106");

    private const string Question = "Is 3.2 released, or should I compare the docs with 3.1?";
    private const string Prompt = "Check this repository for outdated and vulnerable packages.";
    private const string DependencyReport = "3 packages are behind. I opened pull request #482 with the two safe updates, and SHIP-432 covers the React Router 8 upgrade.";

    private static readonly RitualSchedule Weekdays = new(RitualScheduleKind.DaysOfWeek, "02:00", [1, 2, 3, 4, 5], null, null, null);

    private static readonly IReadOnlyList<RitualNextRunDto> NextRuns =
    [
        NextRun(At(20, 19, 0), "Mon 21 Dec 02:00", "20 Dec 19:00 UTC"),
        NextRun(At(21, 19, 0), "Tue 22 Dec 02:00", "21 Dec 19:00 UTC"),
        NextRun(At(22, 19, 0), "Wed 23 Dec 02:00", "22 Dec 19:00 UTC"),
        NextRun(At(23, 19, 0), "Thu 24 Dec 02:00", "23 Dec 19:00 UTC"),
        NextRun(At(24, 19, 0), "Fri 25 Dec 02:00", "24 Dec 19:00 UTC"),
    ];

    public static RitualListDto List { get; } = new(
        true,
        "Bangkok",
        false,
        [
            new(
                Ritual1, "Broken link check", "Every 2 hours, starting at 00:00", true, At(20, 5, 0), "Today 12:00", "05:00 UTC",
                new RitualLastRunDto(Run101, RitualRunState.Working, "Checking 412 links on the help pages", "Today 10:00")),
            new(
                Ritual2, "Nightly dependency check", "Weekdays at 02:00", true, At(20, 19, 0), "Mon 21 Dec 02:00", "Sun 19:00 UTC",
                new RitualLastRunDto(Run102, RitualRunState.Completed, DependencyReport, "Fri 02:00")),
            new(Ritual3, "Stale pull request sweep", "Mondays at 09:00", false, null, null, null, null),
        ]);

    public static RitualMarkDto Mark { get; } = new(2);

    public static RitualSchedulePreviewDto Preview { get; } = new(null, "0 19 * * 0-4", "Weekdays at 02:00", NextRuns);

    public static RitualCreatedDto Created { get; } = new(Ritual2);

    public static RitualRunNowDto RunNow { get; } = new(Run106);

    public static RitualDto Ritual { get; } = new(
        Ritual2,
        "Nightly dependency check",
        Prompt,
        true,
        true,
        "Weekdays at 02:00",
        "Bangkok",
        "0 19 * * 0-4",
        NextRuns.Take(3).ToList(),
        new RitualRunsAsDto(new Guid("0193e000-0000-7000-8000-000000000301"), "Priya Shah", true, "12 Dec"),
        new RitualConnectionDto("agent-relay", true),
        43,
        "22 Oct");

    public static RitualRunsDto Runs { get; } = new(
        [
            new(Run102, RitualRunState.Completed, null, "Fri 18 Dec 02:00", DependencyReport, RitualRunTriggerDto.Schedule, "Schedule", "14 min", false),
            new(Run103, RitualRunState.Completed, null, "Thu 17 Dec 15:20", "Nothing is behind.", RitualRunTriggerDto.Manual, "Priya, Run now", "6 min", false),
            new(
                Run104, RitualRunState.Skipped, RitualRunReasonDto.Missed, "Thu 17 Dec 02:00", "ShipLean was down until 09:10, past the 6-hour limit for a late start.",
                RitualRunTriggerDto.Schedule, "Schedule", null, false),
            new(
                Run105, RitualRunState.Failed, null, "Tue 15 Dec 02:00", "The agent connection didn't take the job: 503 Service Unavailable.",
                RitualRunTriggerDto.Schedule, "Schedule", null, true),
        ],
        Run105);

    public static RitualRunDetailDto Run { get; } = new(
        new RitualRunDto(Run106, RitualRunState.NeedsInput, null, "Sun 20 Dec 06:00", Question, RitualRunTriggerDto.Schedule, "Schedule", null, false),
        Question,
        null,
        "Sun 27 Dec 06:00",
        "Priya Shah",
        new AgentSessionDto(
            new Guid("1e3f5a7c-9d02-4b46-8e68-0a2c4e6f8b19"),
            "agent-relay",
            "inputRequired",
            true,
            false,
            At(19, 23, 0),
            "4h ago",
            At(19, 23, 6),
            "4h ago",
            null,
            [],
            [],
            [
                new AgentActivityDto(
                    new Guid("0000000f-0000-4000-8001-000000000001"), "elicitation", Question, null, null, null, false, null,
                    At(19, 23, 6), "4h ago"),
            ],
            null,
            null,
            null,
            null,
            []));

    public static RitualFormDto Form(Guid? ritualId) => new(
        "Bangkok",
        "agent-relay",
        [
            new RitualConnectionOptionDto(new Guid("0193e000-0000-7000-8000-000000000201"), "agent-relay"),
            new RitualConnectionOptionDto(new Guid("0193e000-0000-7000-8000-000000000202"), "docs-relay"),
        ],
        ritualId is null ? null : new RitualFormValuesDto(Ritual2, "Nightly dependency check", Prompt, Weekdays, null, true));

    private static RitualNextRunDto NextRun(DateTimeOffset at, string label, string utcLabel) => new(at, label, utcLabel);

    private static DateTimeOffset At(int day, int hour, int minute) => new(2026, 12, day, hour, minute, 0, TimeSpan.Zero);
}
