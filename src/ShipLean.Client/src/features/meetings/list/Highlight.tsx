import { meetingsListTestIds as ids } from '../listTestIds';

const escapeRegex = (word: string) => word.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

// `text` with every occurrence of the search words wrapped in <mark>, whatever the case. The text is split and rendered as
// React nodes, never written as HTML, so a title with markup in it stays text.
export function Highlight({ text, words }: { text: string; words: string | undefined }) {
  const terms = (words ?? '').split(/\s+/).filter(Boolean);
  if (terms.length === 0) return <>{text}</>;
  const pattern = new RegExp(`(${terms.map(escapeRegex).join('|')})`, 'gi');
  // split with one capture group puts the matches at the odd positions.
  const parts = text.split(pattern);
  return (
    <>
      {parts.map((part, index) =>
        index % 2 === 1 ? (
          <mark
            key={index}
            data-testid={ids.rowMark}
            className="rounded-[2px] bg-[color-mix(in_srgb,var(--color-warn)_35%,transparent)] px-px text-inherit"
          >
            {part}
          </mark>
        ) : (
          part
        ),
      )}
    </>
  );
}
