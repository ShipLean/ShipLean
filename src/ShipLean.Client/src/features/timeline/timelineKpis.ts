import type { FeatureTimelineViewDto } from '@shiplean/core/api/views';

/** The four header figures (the component writes the words). A null figure is not known yet. */
export interface TimelineKpiFigures {
  /** Whole days from Added to Finished, or to now while running. */
  leadDays: number | null;
  /** A finished Feature's build time, as the server labels it ("2 h"); the calendar days so far while running. */
  execution: { value: string; unit: string } | null;
  tasksStarted: number;
  tasksTotal: number;
  notStarted: number;
  noStart: number;
  reviews: number;
  changesRequested: number;
}

function execution({ finished, execution: ran }: FeatureTimelineViewDto) {
  if (finished) {
    if (ran.builtLabel === null) return null;
    const [value = '', unit = ''] = ran.builtLabel.split(' ');
    return { value, unit };
  }
  return ran.calendarDays === null ? null : { value: String(ran.calendarDays), unit: 'days' };
}

export function timelineKpis(view: FeatureTimelineViewDto): TimelineKpiFigures {
  const gapDays = view.gaps.flatMap((g) => (g.days === null ? [] : [g.days]));
  const reviews = view.bars.flatMap((b) => b.reviews);
  const notStarted = view.notStarted.filter((n) => n.type === 'task').length;
  return {
    leadDays: gapDays.length === 0 ? null : Math.round(gapDays.reduce((a, b) => a + b, 0)),
    execution: execution(view),
    tasksStarted: view.bars.filter((b) => !b.inferred).length,
    tasksTotal: view.bars.length + notStarted,
    notStarted,
    noStart: view.bars.filter((b) => b.inferred).length,
    reviews: reviews.length,
    changesRequested: reviews.filter((r) => r.verdict === 'changesRequested').length,
  };
}
