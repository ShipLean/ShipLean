import { componentTestIds } from './testIds';

const percent = (part: number, total: number) =>
  total === 0 ? 0 : Math.round((part / total) * 100);

/** A progress bar of what is done and what is in progress out of a total; the rest of the track is not started. */
export function SplitBar({
  done,
  inProgress,
  total,
  unit,
}: {
  done: number;
  inProgress: number;
  total: number;
  /** What the numbers count, for the bar's label: "points", "stories and bugs". */
  unit: string;
}) {
  const donePercent = percent(done, total);
  const progressPercent = percent(inProgress, total);
  return (
    <span
      role="img"
      aria-label={`${done} done and ${inProgress} in progress of ${total} ${unit}`}
      data-testid={componentTestIds.splitBar}
      data-done={donePercent}
      data-in-progress={progressPercent}
      className="flex h-1.5 w-full overflow-hidden rounded-[3px] bg-sunken"
    >
      <i className="h-full bg-good" style={{ width: `${donePercent}%` }} />
      <i
        className="h-full"
        style={{ width: `${progressPercent}%`, background: 'var(--state-in-progress)' }}
      />
    </span>
  );
}
