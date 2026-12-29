import { useState } from 'react';
import type { EstimateUnit } from '@shiplean/core/api/estimates';
import { parseTokens } from '@shiplean/core/tokens';
import { Sheet } from '../../../touch/Sheet';
import { backlogTestIds as ids } from '../testIds';

const buttonClass =
  'min-h-[var(--touch-target)] rounded-control border border-edge px-4 text-[length:var(--text-base)] font-medium disabled:text-ink-muted';

/** The bar's estimate sheet: a 16px field, Set for a value and Clear to remove the estimate from every selected row. */
export function BulkPointsSheet({
  unit,
  onSet,
  onClose,
}: {
  unit: EstimateUnit;
  onSet: (value: number | null) => void;
  onClose: () => void;
}) {
  const [text, setText] = useState('');
  const [invalid, setInvalid] = useState(false);
  const tokens = unit === 'tokens';
  const trimmed = text.trim();
  const parsed = tokens ? parseTokens(trimmed) : null;
  const value = parsed
    ? parsed.ok
      ? parsed.value
      : null
    : trimmed === ''
      ? null
      : Number(trimmed);
  const valid = value !== null && Number.isFinite(value) && value >= 0;
  const set = (next: number | null) => {
    onSet(next);
    onClose();
  };
  // Bad tokens keep the sheet open and say so.
  const submit = () => {
    if (valid) set(value);
    else if (tokens && trimmed !== '') setInvalid(true);
  };
  const name = tokens ? 'Set estimate' : 'Points';
  return (
    <Sheet open title={name} onClose={onClose}>
      <div className="grid gap-2">
        <input
          type={tokens ? 'text' : 'number'}
          min={tokens ? undefined : 0}
          step={tokens ? undefined : 'any'}
          // A phone's number pad has no k or m.
          inputMode={tokens ? 'text' : 'decimal'}
          data-testid={ids.bulkSheetPointsInput}
          aria-label={name}
          aria-invalid={tokens ? invalid : undefined}
          placeholder={tokens ? 'Tokens, such as 60k' : 'Points'}
          value={text}
          className="h-11 w-full rounded-control border border-edge bg-panel px-3 text-[length:var(--text-base)] tabular-nums aria-invalid:border-alert"
          onChange={(event) => {
            setText(event.target.value);
            setInvalid(false);
          }}
          onKeyDown={(event) => {
            if (event.key === 'Enter') {
              event.preventDefault();
              submit();
            }
          }}
        />
        {invalid ? (
          <p role="alert" className="m-0 text-[length:var(--text-sm)] text-alert">
            Write tokens, such as 60k or 1.5m.
          </p>
        ) : null}
        <div className="flex gap-2 pt-1">
          <button
            type="button"
            data-testid={ids.bulkSheetPointsClear}
            className={buttonClass}
            onClick={() => set(null)}
          >
            Clear
          </button>
          <button
            type="button"
            data-testid={ids.bulkSheetPointsSet}
            disabled={tokens ? trimmed === '' : !valid}
            className={`${buttonClass} flex-1 border-signal bg-signal text-signal-ink disabled:border-edge disabled:bg-transparent`}
            onClick={submit}
          >
            Set
          </button>
        </div>
      </div>
    </Sheet>
  );
}
