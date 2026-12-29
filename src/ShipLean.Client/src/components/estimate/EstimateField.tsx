import { useId, useRef, useState } from 'react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import { formatTokens, parseTokens } from '@shiplean/core/tokens';
import { FieldCell } from '../../features/workItem/form/FieldCell';
import { inputClass } from '../../features/workItem/form/inputClasses';
import { estimateTestIds as ids } from './testIds';
import { tokensText } from './tokensText';

const linkClass =
  'cursor-pointer font-semibold text-signal hover:underline touch:inline-flex touch:min-h-[var(--touch-target)] touch:items-center';

const ONE = { stories: 'story', tasks: 'task', items: 'item' } as const;

/**
 * The Estimate cell of an item's page. It never saves by itself: onChange gives the number typed, null for an empty field,
 * or undefined while the text is not a number, so a form can hold its Save. It is controlled: the form passes that
 * undefined back as value and the text is kept; any other value that differs from the text replaces it.
 */
export function EstimateField({
  tokens,
  childNoun,
  childCount,
  value,
  changed,
  onChange,
}: {
  tokens: TokenEstimateDto;
  childNoun: 'stories' | 'tasks' | 'items';
  childCount: number;
  value: number | null | undefined;
  changed: boolean;
  onChange: (value: number | null | undefined) => void;
}) {
  const inputId = useId();
  const noteId = useId();
  const input = useRef<HTMLInputElement>(null);
  const [text, setText] = useState(() => tokensText(value ?? null));
  const parsed = parseTokens(text);

  // A value that changed from outside (a reload, a save, a discard) replaces the text; the user's own typing already agrees.
  if (value !== undefined && !(parsed.ok && parsed.value === value)) setText(tokensText(value));

  const { childSum, unestimated } = tokens;

  function type(next: string) {
    const typed = parseTokens(next);
    setText(next);
    onChange(typed.ok ? typed.value : undefined);
  }

  /** The button goes away once pressed, so the focus moves to the field it filled. */
  function fill(next: string) {
    type(next);
    input.current?.focus();
  }

  function note() {
    if (!parsed.ok) return 'Type a number, such as 60k or 1.5m';

    const small = parsed.value;
    if (/^\s*\d+\s*$/.test(text) && small !== null && small >= 1 && small <= 999) {
      return (
        <>
          {small} tokens.{' '}
          <button
            type="button"
            data-testid={ids.useThousands}
            className={linkClass}
            onClick={() => fill(`${small}k`)}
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
          <span data-testid={ids.sum} className={over ? 'font-semibold text-caution' : ''}>
            Σ{formatTokens(childSum)}
          </span>
          {unestimated > 0 ? (
            <>
              {' '}
              <span data-testid={ids.missing} className="font-semibold text-caution">
                +{unestimated}?
              </span>
            </>
          ) : null}
          <br />
          <button
            type="button"
            data-testid={ids.useSum}
            className={linkClass}
            onClick={() => fill('')}
          >
            Use the sum
          </button>
        </>
      );
    }

    return (
      <>
        Sum of {childCount} {childCount === 1 ? ONE[childNoun] : childNoun}
        {unestimated > 0 ? (
          <span data-testid={ids.missing} className="font-semibold text-caution">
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
          ref={input}
          id={inputId}
          data-testid={ids.fieldInput}
          aria-describedby={noteId}
          aria-invalid={!parsed.ok}
          autoComplete="off"
          placeholder={childSum === null ? '?' : `Σ${formatTokens(childSum)}`}
          className={`${inputClass} w-24 tabular-nums aria-invalid:border-alert placeholder:text-ink-muted touch:h-9 touch:w-full`}
          value={text}
          onChange={(event) => type(event.target.value)}
        />
        <p
          id={noteId}
          data-testid={ids.fieldNote}
          aria-live="polite"
          className={`text-[length:var(--text-2xs)] ${parsed.ok ? 'text-ink-muted' : 'text-alert'}`}
        >
          {note()}
        </p>
      </div>
    </FieldCell>
  );
}
