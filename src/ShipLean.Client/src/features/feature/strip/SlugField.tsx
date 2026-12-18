import { FieldCell } from '../../workItem/form/FieldCell';
import { useTouchShell } from '../../../touch/useTouchShell';
import { featureTestIds as ids } from '../testIds';

// The Feature's slug: set at creation, read-only after, with a button that copies it. Above 900px it is a small grey
// mono chip (feature.html .slug).
export function SlugField({ slug }: { slug: string | null }) {
  const { touch } = useTouchShell();
  return (
    <FieldCell label="Slug" field="slug" changed={false}>
      <span className="inline-flex h-7 items-center gap-2 text-[length:var(--text-sm)]">
        <code
          data-testid={ids.stripSlug}
          className={
            touch
              ? 'font-[family-name:var(--font-mono)]'
              : 'rounded-[var(--radius-xs)] bg-sunken px-1.5 py-px font-[family-name:var(--font-mono)] text-[length:var(--text-xs)]'
          }
        >
          {slug ?? 'none'}
        </code>
        {slug ? (
          <button
            type="button"
            aria-label="Copy slug"
            className="rounded-control px-1 text-[length:var(--text-xs)] text-signal hover:bg-signal-soft touch:min-h-[var(--touch-target)] touch:min-w-[var(--touch-target)]"
            onClick={() => void navigator.clipboard.writeText(slug)}
          >
            Copy
          </button>
        ) : null}
      </span>
    </FieldCell>
  );
}
