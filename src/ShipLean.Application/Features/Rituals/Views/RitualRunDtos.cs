using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;
using ShipLean.Core;

namespace ShipLean.Application.Features.Rituals.Views;

// A run row as the wire shapes: every label is built here, in the viewer's zone.
internal static class RitualRunDtos
{
    public static RitualRunDto From(RitualRunRow run, ProjectRole viewer, TimeZoneInfo zone) => new(
        run.Id,
        RitualRunTexts.State(run),
        RitualRunTexts.Reason(run),
        DisplayDate.DayClock(RitualRunTexts.At(run), zone),
        RitualRunTexts.Text(run, viewer, zone),
        RitualRunTexts.Trigger(run),
        RitualRunTexts.StartedByLabel(run, zone),
        RitualRunTexts.TookLabel(run),
        run.SeenAt is null && RitualRunTexts.NeedsAttention(run));

    public static RitualLastRunDto LastRun(RitualRunRow run, ProjectRole viewer, DateTimeOffset now, TimeZoneInfo zone) => new(
        run.Id,
        RitualRunTexts.State(run),
        RitualRunTexts.Text(run, viewer, zone),
        DisplayDate.LastClock(RitualRunTexts.At(run), now, zone));
}
