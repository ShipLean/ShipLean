import { useEffect, useRef, useState } from 'react';
import { useDebouncedValue } from '../../../../workItem/form/description/useDebouncedValue';
import { settingsTestIds as ids } from '../../../testIds';

const DEBOUNCE_MS = 300;

/** The search box: writes to the address once typing settles, and follows the address when something else changes it. */
export function RunsSearch({
  value,
  onWrite,
}: {
  value: string;
  onWrite: (words: string) => void;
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
    onWrite(next);
  }, [settled, onWrite]);

  useEffect(() => {
    if (value === lastWritten.current) return;
    lastWritten.current = value;
    setText(value);
  }, [value]);

  return (
    <input
      data-testid={ids.agentRunsSearch}
      type="search"
      maxLength={200}
      className="field min-w-[200px] flex-[1_1_280px] touch:h-[var(--touch-target)] touch:w-full"
      placeholder="Search item, title, person, error or run id"
      aria-label="Search agent runs"
      value={text}
      onChange={(event) => setText(event.target.value)}
    />
  );
}
