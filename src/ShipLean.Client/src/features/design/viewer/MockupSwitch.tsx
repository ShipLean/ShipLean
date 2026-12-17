import { designTestIds } from '../testIds';

export const PICTURES = 'pictures';

// Switches between a Feature's HTML pages and its pictures: a segmented control, and a select on a phone.
// `value` is a page's file name, or PICTURES.
export function MockupSwitch({
  pages,
  screenCount,
  value,
  onChange,
}: {
  pages: string[];
  screenCount: number;
  value: string;
  onChange: (value: string) => void;
}) {
  const options = [
    ...pages.map((name) => ({ value: name, text: name, id: designTestIds.mockupPageOption })),
    ...(screenCount > 0
      ? [
          {
            value: PICTURES,
            text: `Pictures ${screenCount}`,
            id: designTestIds.mockupPicturesOption,
          },
        ]
      : []),
  ];
  return (
    <>
      <div
        role="group"
        aria-label="Show"
        className="inline-flex h-(--control-height) overflow-hidden rounded-[var(--radius-sm)] border border-edge bg-panel touch:hidden"
      >
        {options.map((option) => (
          <button
            key={option.value}
            type="button"
            data-testid={option.id}
            aria-pressed={option.value === value}
            onClick={() => onChange(option.value)}
            className="border-l border-edge px-3 text-[length:var(--text-sm)] font-medium text-ink-muted first:border-l-0 aria-pressed:bg-signal-soft aria-pressed:text-ink"
          >
            {option.text}
          </button>
        ))}
      </div>
      <select
        aria-label="Show"
        data-testid={designTestIds.mockupPageSelect}
        value={value}
        onChange={(event) => onChange(event.target.value)}
        className="field hidden min-h-(--touch-target) touch:block"
      >
        {options.map((option) => (
          <option key={option.value} value={option.value}>
            {option.text}
          </option>
        ))}
      </select>
    </>
  );
}
