import { useState } from 'react';
import type { EstimateUnit } from '@shiplean/core/api/estimates';
import { parseTokens } from '@shiplean/core/tokens';
import { inputClass } from '../../workItem/form/inputClasses';
import { backlogTestIds as ids } from '../testIds';

type OnSet = (value: number | null) => void;

/** The same in tokens: bad text stays in the field and sets nothing. */
function TokensBody({ onSet }: { onSet: OnSet }) {
  const [text, setText] = useState('');
  const [invalid, setInvalid] = useState(false);
  return (
    <form
      className="grid gap-1 p-1"
      onSubmit={(event) => {
        event.preventDefault();
        const parsed = parseTokens(text);
        if (parsed.ok) onSet(parsed.value);
        else setInvalid(true);
      }}
    >
      <div className="flex gap-1">
        <input
          autoFocus
          data-testid={ids.bulkPointsInput}
          aria-label="Set estimate"
          aria-invalid={invalid}
          placeholder="Empty clears"
          className={`${inputClass} w-28 aria-invalid:border-alert`}
          value={text}
          onChange={(event) => {
            setText(event.target.value);
            setInvalid(false);
          }}
        />
        <button type="submit" data-testid={ids.bulkMenuOption} className="btn-ghost">
          Set
        </button>
      </div>
      {invalid ? (
        <span role="alert" className="text-[length:var(--text-xs)] text-alert">
          Write tokens, such as 60k
        </span>
      ) : null}
    </form>
  );
}

/** A field and Set: a value sets the estimate on every selected row, an empty field clears it. */
export function PointsMenuBody({ unit, onSet }: { unit: EstimateUnit; onSet: OnSet }) {
  return unit === 'tokens' ? <TokensBody onSet={onSet} /> : <NumberBody onSet={onSet} />;
}

function NumberBody({ onSet }: { onSet: OnSet }) {
  const [text, setText] = useState('');
  const trimmed = text.trim();
  const points = trimmed === '' ? null : Number(trimmed);
  const valid = points === null || (Number.isFinite(points) && points >= 0);
  return (
    <form
      className="flex gap-1 p-1"
      onSubmit={(event) => {
        event.preventDefault();
        if (valid) onSet(points);
      }}
    >
      <input
        autoFocus
        type="number"
        min={0}
        step="any"
        data-testid={ids.bulkPointsInput}
        aria-label="Points"
        placeholder="Empty clears"
        className={`${inputClass} w-28`}
        value={text}
        onChange={(event) => setText(event.target.value)}
      />
      <button
        type="submit"
        data-testid={ids.bulkMenuOption}
        disabled={!valid}
        className="btn-ghost disabled:opacity-50"
      >
        Set
      </button>
    </form>
  );
}
