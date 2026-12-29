import { FIELD_IDS } from '@shiplean/core/api/persisted';
import type { FieldChange } from '@shiplean/core/api/persisted';
import { tokensText } from '../../../components/estimate/tokensText';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';

// A meeting's transcript and summary are not work item fields: they get a name of their own here.
const MEETING_LABELS: Record<string, string> = { transcript: 'Transcript', summary: 'Summary' };

const labelOf = (field: string): string =>
  FIELD_IDS.find((definition) => definition.id === field)?.label ?? MEETING_LABELS[field] ?? field;

const SHORT = 60;

// A value the rail can show as it is: a number, a short string, or a list of short strings (tags). Anything else is null.
function plain(value: FieldChange['from']): string | null {
  if (value === null) return 'none';
  if (typeof value === 'number') return String(value);
  if (typeof value === 'string') return value.length <= SHORT ? value : null;
  if (Array.isArray(value) && value.every((entry) => typeof entry === 'string')) {
    const joined = value.length === 0 ? 'none' : value.join(', ');
    return joined.length <= SHORT ? joined : null;
  }
  return null;
}

// An estimate is written as tokens are typed (60k).
const estimate = (value: FieldChange['from']): string | null =>
  typeof value === 'number' ? tokensText(value) : plain(value);

// From → to for a change: the server's labels where it gave them (states, people, sprints), otherwise the values when
// they are short. Long text, checklists and links have nothing short to show: they say "changed".
function summary(change: FieldChange): { from: string; to: string } | { word: string } {
  // An overwritten meeting text keeps no old or new value, only that it was edited (D5).
  if (change.from === null && change.to === null && change.toLabel === 'edited') {
    return { word: 'edited' };
  }
  if (change.fromLabel !== null || change.toLabel !== null) {
    return { from: change.fromLabel ?? 'none', to: change.toLabel ?? 'none' };
  }
  const write = change.field === 'estimateTokens' ? estimate : plain;
  const from = write(change.from);
  const to = write(change.to);
  return from !== null && to !== null ? { from, to } : { word: 'changed' };
}

// One field of a revision: its name and what it changed from and to. On a desktop the name is grey and the new value
// bold (decisions.html .diffs); the touch layout keeps its own look, with the name bold and both values grey.
export function RevisionChange({ change }: { change: FieldChange }) {
  const { touch } = useTouchShell();
  const text = summary(change);
  if (touch) {
    return (
      <li
        data-testid={ids.revisionChange}
        data-field={change.field}
        className="flex flex-wrap gap-x-1.5 text-[length:var(--text-sm)]"
      >
        <span className="font-medium">{labelOf(change.field)}</span>
        <span className="text-ink-muted">
          {'word' in text ? text.word : `${text.from} → ${text.to}`}
        </span>
      </li>
    );
  }
  return (
    <li
      data-testid={ids.revisionChange}
      data-field={change.field}
      className="[overflow-wrap:anywhere]"
    >
      <span className="mr-1 text-ink-muted">{labelOf(change.field)}</span>
      {'word' in text ? (
        text.word
      ) : (
        <>
          <span className="text-ink-muted">{text.from}</span>
          {' → '}
          <b className="font-semibold">{text.to}</b>
        </>
      )}
    </li>
  );
}
