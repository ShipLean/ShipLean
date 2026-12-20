import type { DesignMockupCountsDto, MockupLabel } from '@shiplean/core/api/design';
import { designTestIds as ids } from '../testIds';
import { MOCKUP_LABELS } from './mockupsAddress';

const button =
  'cursor-pointer border-r border-edge bg-panel px-3 py-1 touch:min-h-[var(--touch-target)] text-[length:var(--text-sm)] whitespace-nowrap text-ink-muted last:border-r-0 aria-pressed:bg-signal-soft aria-pressed:font-semibold aria-pressed:text-ink';

function Count({ n }: { n: number }) {
  return <span className="tabular-nums"> {n}</span>;
}

/** The title, what the page lists and the label filter: All N, then each label with rows. On a phone only All N. */
export function MockupsToolbar({
  counts,
  label,
  onLabel,
  reviewOn = false,
}: {
  counts: DesignMockupCountsDto;
  label: MockupLabel | null;
  onLabel: (label: MockupLabel | null) => void;
  /** Design review is on: the subtitle names designs too. */
  reviewOn?: boolean;
}) {
  return (
    <div
      data-testid={ids.listToolbar}
      className="sticky top-0 z-10 flex flex-wrap items-center gap-3 border-b border-edge bg-panel px-4 py-2 touch:static"
    >
      <b className="text-[length:var(--text-md)]">Mock-ups</b>
      <span className="text-[length:var(--text-sm)] text-ink-muted touch:hidden">
        {reviewOn
          ? 'Screen mock-ups and designs to review on this project’s Features'
          : 'Files marked “Screen mock-up” on this project’s Features'}
      </span>
      <span className="flex-1" />
      <div
        role="group"
        aria-label="Show"
        data-testid={ids.listFilter}
        className="inline-flex overflow-hidden rounded-control border border-edge"
      >
        <button
          type="button"
          data-testid={ids.listFilterOption}
          data-value="all"
          aria-pressed={label === null}
          className={button}
          onClick={() => onLabel(null)}
        >
          All
          <Count n={counts.all} />
        </button>
        {MOCKUP_LABELS.filter((option) => counts[option.id] > 0).map((option) => (
          <button
            key={option.id}
            type="button"
            data-testid={ids.listFilterOption}
            data-value={option.id}
            aria-pressed={label === option.id}
            className={`${button} touch:hidden`}
            onClick={() => onLabel(option.id)}
          >
            {option.words}
            <Count n={counts[option.id]} />
          </button>
        ))}
      </div>
    </div>
  );
}
