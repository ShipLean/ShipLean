import { useEffect, useRef, useState } from 'react';
import { useDebouncedValue } from '../../workItem/form/description/useDebouncedValue';
import { meetingsListTestIds as ids } from '../listTestIds';

const DEBOUNCE_MS = 300;

// The search text over title and summary: it keeps what is typed, writes it to the address once typing settles, and
// follows the address when something else changes it (Clear, Back).
export function MeetingsSearchBox({
  value,
  onWrite,
}: {
  value: string;
  onWrite: (words: string | undefined) => void;
}) {
  const [text, setText] = useState(value);
  const settled = useDebouncedValue(text, DEBOUNCE_MS);
  const lastWritten = useRef(value);
  const lastSettled = useRef(settled);

  useEffect(() => {
    if (lastSettled.current === settled) return;
    lastSettled.current = settled;
    const next = settled.trim();
    if (next === lastWritten.current) return;
    lastWritten.current = next;
    onWrite(next === '' ? undefined : next);
  }, [settled, onWrite]);

  useEffect(() => {
    if (value === lastWritten.current) return;
    lastWritten.current = value;
    setText(value);
  }, [value]);

  return (
    <input
      data-testid={ids.search}
      type="search"
      className="field min-w-[200px] flex-[1_1_280px] touch:h-[var(--touch-target)] touch:w-full"
      placeholder="Search titles and summaries"
      aria-label="Search meetings"
      value={text}
      onChange={(event) => setText(event.target.value)}
    />
  );
}
