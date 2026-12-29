import { useId, useState } from 'react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import { formatTokens, parseTokens } from '@shiplean/core/tokens';
import { FieldCell } from '../../features/workItem/form/FieldCell';
import { inputClass } from '../../features/workItem/form/inputClasses';
import { estimateTestIds as ids } from './testIds';

const textOf = (value: number | null) => (value === null ? '' : formatTokens(value));

const linkClass = 'cursor-pointer font-semibold text-signal hover:underline';

/**
 * The Estimate cell of an item's page. It never saves by itself: onChange gives the number typed, null for an empty field,
 * or undefined while the text is not a number, so a form can hold its Save.
 */
export function EstimateField({
  tokens,
  childNoun,
  value,
  changed,
  onChange,
}: {
  tokens: TokenEstimateDto;
  type: WorkItemTypeId;
  childNoun: 'stories' | 'tasks' | 'items';
  value: number | null;
  changed: boolean;
  onChange: (value: number | null | undefined) => void;
}) {
  const inputId = useId();
  const noteId = useId();
  const [draft, setDraft] = useState({ text: textOf(value), value, changed });

  // The text follows a value that changed from outside (a reload, a save, a discard), and is otherwise left as typed.
  if (draft.value !== value || draft.changed !== changed) {
    const typed = parseTokens(draft.text);
    const outside = draft.value !== value || (draft.changed && !changed);
    const stale = outside && !(typed.ok && typed.value === value);
    setDraft({ text: stale ? textOf(value) : draft.text, value, changed });
  }

  const { childSum, unestimated } = tokens;
  const parsed = parseTokens(draft.text);

  function type(text: string) {
    const next = parseTokens(text);
    setDraft({ ...draft, text });
    onChange(next.ok ? next.value : undefined);
  }

  function note() {
    if (!parsed.ok) return 'Type a number, such as 60k or 1.5m';

    const small = parsed.value;
    if (/^\s*\d+\s*$/.test(draft.text) && small !== null && small >= 1 && small <= 999) {
      return (
        <>
          {small} tokens.{' '}
          <button
            type="button"
            data-testid={ids.useThousands}
            className={linkClass}
            onClick={() => type(`${small}k`)}
          >
            Use {small}k
          </button>
        </>
      );
    }

    if (childSum === null) return 'For example 60k or 1.5m';

    if (parsed.value !== null) {
      // Worked out from what is typed, so that it follows the draft: more than 25 % over is amber.
      const over = childSum > parsed.value * 1.25;
      return (
        <>
          Own estimate. Children:{' '}
          <span data-testid={ids.sum} className={over ? 'text-caution' : ''}>
            Σ{formatTokens(childSum)}
          </span>
          {unestimated > 0 ? (
            <>
              {' '}
              <span data-testid={ids.missing} className="text-caution">
                +{unestimated}?
              </span>
            </>
          ) : null}
          <br />
          <button
            type="button"
            data-testid={ids.useSum}
            className={linkClass}
            onClick={() => type('')}
          >
            Use the sum
          </button>
        </>
      );
    }

    return (
      <>
        Sum of its {childNoun}
        {unestimated > 0 ? (
          <span data-testid={ids.missing} className="text-caution">
            , plus {unestimated} unestimated
          </span>
        ) : null}
      </>
    );
  }

  return (
    <FieldCell label="Estimate" field="estimateTokens" changed={changed} htmlFor={inputId}>
      <div data-testid={ids.field} className="grid justify-items-start gap-0.5">
        <input
          id={inputId}
          data-testid={ids.fieldInput}
          aria-describedby={noteId}
          aria-invalid={!parsed.ok}
          autoComplete="off"
          placeholder={childSum === null ? '?' : `Σ${formatTokens(childSum)}`}
          className={`${inputClass} w-24 tabular-nums aria-invalid:border-alert touch:h-9 touch:w-full`}
          value={draft.text}
          onChange={(event) => type(event.target.value)}
        />
        <p
          id={noteId}
          data-testid={ids.fieldNote}
          className={`text-[length:var(--text-2xs)] ${parsed.ok ? 'text-ink-muted' : 'text-alert'}`}
        >
          {note()}
        </p>
      </div>
    </FieldCell>
  );
}
