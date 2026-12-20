using System.Globalization;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Rituals;
using ShipLean.Core;

namespace ShipLean.Application.Features.Rituals.Views;

// What a run is and what its row says, for a viewer: the state, the reason, the plain text of at most two lines and the labels beside it.
internal static class RitualRunTexts
{
    // A scheduled run counts as started late when it was created more than this long after its due time.
    private static readonly TimeSpan LateAfter = TimeSpan.FromMinutes(2);

    private const int MaxLines = 2;

    public static RitualRunState State(RitualRunRow run) => run.Outcome switch
    {
        "skipped" => RitualRunState.Skipped,
        "blocked" => RitualRunState.Blocked,
        _ => run.SessionState switch
        {
            "submitted" => RitualRunState.Starting,
            "working" => RitualRunState.Working,
            "inputRequired" => RitualRunState.NeedsInput,
            "completed" => RitualRunState.Completed,
            "failed" => RitualRunState.Failed,
            "stale" => RitualRunState.Stale,
            "canceled" => RitualRunState.Canceled,
            var other => throw new InvalidOperationException($"A started run has the session state '{other}'."),
        },
    };

    public static RitualRunReason? Reason(RitualRunRow run) => run.Reason switch
    {
        null => null,
        "stillRunning" => RitualRunReason.StillRunning,
        "waitingForAnswer" => RitualRunReason.WaitingForAnswer,
        "missed" => RitualRunReason.Missed,
        "noConnection" => RitualRunReason.NoConnection,
        "noRepository" => RitualRunReason.NoRepository,
        "ritualsOff" => RitualRunReason.RitualsOff,
        "actorLeft" => RitualRunReason.ActorLeft,
        var other => throw new InvalidOperationException($"A run has the reason '{other}'."),
    };

    public static RitualRunTrigger Trigger(RitualRunRow run) => run.Trigger == "manual" ? RitualRunTrigger.Manual : RitualRunTrigger.Schedule;

    // Only a run that started can have started late: a skipped or blocked one is written when a node claims it, whenever that was.
    public static bool StartedLate(RitualRunRow run) => run.Outcome == "started" && run.ScheduledFor is { } due && run.CreatedAt - due > LateAfter;

    public static bool NeedsAttention(RitualRunRow run) => State(run) is RitualRunState.Failed or RitualRunState.Stale or RitualRunState.Blocked;

    public static string Text(RitualRunRow run, ProjectRole viewer, TimeZoneInfo zone) => Clamp(Full(run, viewer, zone));

    // "Schedule", "Schedule, at 05:40" for a run that started late, and "Priya, Run now".
    public static string StartedByLabel(RitualRunRow run, TimeZoneInfo zone)
    {
        if (Trigger(run) == RitualRunTrigger.Manual)
        {
            return $"{FirstName(run.StartedByName)}, Run now";
        }

        return StartedLate(run) ? $"Schedule, at {DisplayDate.Time(run.CreatedAt, zone)}" : "Schedule";
    }

    // The moment the run belongs to: its due time, or when Run now was pressed.
    public static DateTimeOffset At(RitualRunRow run) => run.ScheduledFor ?? run.CreatedAt;

    public static string? TookLabel(RitualRunRow run)
        => State(run) == RitualRunState.Completed && run.EndedAt is { } ended ? DisplayDate.Took(ended - run.CreatedAt) : null;

    private static string Full(RitualRunRow run, ProjectRole viewer, TimeZoneInfo zone) => State(run) switch
    {
        RitualRunState.Starting => $"Waiting for {run.ConnectionName}",
        RitualRunState.Working => run.ActivityText ?? "The agent is working.",
        RitualRunState.NeedsInput => run.Question ?? "The agent is waiting for an answer.",
        RitualRunState.Completed => Completed(run, zone),
        RitualRunState.Failed or RitualRunState.Stale => SessionEnd(run, viewer),
        RitualRunState.Canceled => run.StoppedByName is { } name ? $"Stopped by {name}" : AgentEndText.For(AgentEndReasons.Canceled, null),
        RitualRunState.Skipped => Skipped(run, zone),
        _ => Blocked(run),
    };

    private static string Completed(RitualRunRow run, TimeZoneInfo zone)
    {
        var closing = run.ClosingMessage ?? AgentEndText.For(AgentEndReasons.Completed, null);
        return StartedLate(run) ? $"ShipLean was down at {DisplayDate.Time(run.ScheduledFor!.Value, zone)}, so this run started late. {closing}" : closing;
    }

    // The session's own sentence, with the detail only an admin may see left out for a member.
    private static string SessionEnd(RitualRunRow run, ProjectRole viewer)
        => AgentSessionVisibility.Apply(run.EndReason ?? AgentEndReasons.Unknown, run.EndDetail, null, viewer).EndText!;

    private static string Skipped(RitualRunRow run, TimeZoneInfo zone) => Reason(run) switch
    {
        RitualRunReason.StillRunning => "The last run was still going.",
        RitualRunReason.WaitingForAnswer => "The last run was waiting for an answer.",
        _ => Missed(run, zone),
    };

    private static string Missed(RitualRunRow run, TimeZoneInfo zone)
        => run.MissedCount is > 1
            ? $"{run.MissedCount.Value.ToString(CultureInfo.InvariantCulture)} runs were missed while ShipLean was down."
            : $"ShipLean was down until {DisplayDate.Time(run.CreatedAt, zone)}, past the {Limit(run.LateLimitMinutes!.Value)} limit for a late start.";

    private static string Limit(int minutes)
        => minutes % 60 == 0 ? $"{(minutes / 60).ToString(CultureInfo.InvariantCulture)}-hour" : $"{minutes.ToString(CultureInfo.InvariantCulture)}-minute";

    private static string Blocked(RitualRunRow run) => Reason(run) switch
    {
        RitualRunReason.NoConnection => AgentStartMessages.For(AgentStartBlock.NoConnection),
        RitualRunReason.NoRepository => AgentStartMessages.For(AgentStartBlock.NoRepository),
        RitualRunReason.RitualsOff => "Rituals was turned off.",
        _ => $"{run.ActsAsName} left the project. Save the ritual to run it as you.",
    };

    private static string FirstName(string? name) => (name ?? string.Empty).Split(' ', 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

    // At most two lines, as plain text.
    private static string Clamp(string text)
        => string.Join('\n', text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Take(MaxLines)).Trim();
}
