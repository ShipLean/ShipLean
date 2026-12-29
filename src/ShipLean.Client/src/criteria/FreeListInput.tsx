import { useState } from 'react';
import type { CriteriaValue, FieldKind } from '@shiplean/core/api/persisted';
import { parseTokens } from '@shiplean/core/tokens';
import { tokensText } from '../components/estimate/tokensText';
import { criteriaTestIds } from '../features/criteria/testIds';

type Element = string | number | null;

// A comma between two digits belongs to the number of tokens: it groups thousands (12,400), or C4 refuses it (1,5k).
const TOKEN_SEPARATOR = /(?<!\d),|,(?!\d)/;

/** One typed element: a number when the text is one for this kind, else the text, which the clause check refuses. */
function toElement(part: string, kind: FieldKind): Element {
  if (kind === 'tokens') {
    const parsed = parseTokens(part);
    return parsed.ok ? parsed.value : part;
  }
  const numeric = kind === 'number' || kind === 'points';
  return numeric && !Number.isNaN(Number(part)) ? Number(part) : part;
}

function toElements(text: string, kind: FieldKind): Element[] {
  return text
    .split(kind === 'tokens' ? TOKEN_SEPARATOR : ',')
    .map((part) => part.trim())
    .filter((part) => part !== '')
    .map((part) => toElement(part, kind));
}

/**
 * The `in` list of a field with no fixed values, typed as comma-separated text. The text is a local draft, committed on blur so a
 * trailing comma survives typing; it starts over whenever the committed list changes from outside (a removed clause, a reset).
 * Number, points and token lists commit numbers.
 */
export function FreeListInput({
  kind,
  value,
  onChange,
  invalid,
  describedBy,
}: {
  kind: FieldKind;
  value: readonly Element[];
  onChange: (value: CriteriaValue) => void;
  invalid: boolean;
  describedBy: string | undefined;
}) {
  const committed = value
    .map((e) => (kind === 'tokens' && typeof e === 'number' ? tokensText(e) : e))
    .join(', ');
  const [draft, setDraft] = useState(committed);
  const [seen, setSeen] = useState(committed);
  if (seen !== committed) {
    setSeen(committed);
    setDraft(committed);
  }
  return (
    <input
      data-testid={criteriaTestIds.value}
      className="field w-full"
      aria-label="Values, separated by commas"
      aria-invalid={invalid}
      aria-describedby={describedBy}
      value={draft}
      onChange={(event) => setDraft(event.target.value)}
      onBlur={() => onChange(toElements(draft, kind))}
    />
  );
}
