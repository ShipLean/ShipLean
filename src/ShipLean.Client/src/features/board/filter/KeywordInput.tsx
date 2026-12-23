import { useEffect, useState } from 'react';
import { boardTestIds as ids } from '../testIds';

const TYPING_PAUSE_MS = 250;

// The keyword box: the board is asked once typing pauses. It takes a keyword the address changed under it.
export function KeywordInput({
  value,
  onChange,
  className = 'field w-56',
  onDraft,
}: {
  value: string;
  onChange: (value: string) => void;
  className?: string;
  /** Hears every keystroke, before the pause: the Filter sheet applies the last one when it closes. */
  onDraft?: (text: string) => void;
}) {
  const [text, setText] = useState(value);
  // The last keyword this box sent, and the value it last saw: a value that is neither is the address's own change
  // (a link, the side menu), and the box takes it rather than send its old text back.
  const [sent, setSent] = useState(value);
  const [seen, setSeen] = useState(value);
  if (value !== seen) {
    setSeen(value);
    if (value !== sent) setText(value);
    setSent(value);
  }
  useEffect(() => {
    if (text.trim() === value) return undefined;
    const timer = setTimeout(() => {
      setSent(text.trim());
      onChange(text.trim());
    }, TYPING_PAUSE_MS);
    return () => clearTimeout(timer);
  }, [text, value, onChange]);
  return (
    <input
      type="search"
      data-testid={ids.filterKeyword}
      className={className}
      placeholder="Filter by keyword or key"
      aria-label="Filter by keyword"
      value={text}
      onChange={(event) => {
        setText(event.target.value);
        onDraft?.(event.target.value);
      }}
    />
  );
}
