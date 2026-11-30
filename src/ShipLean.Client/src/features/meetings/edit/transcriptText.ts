// Display and preview helpers for meeting text. All of it is worked out in the browser from text already on screen:
// nothing here is sent or stored (D22, D27).

export const REDACTED = '[redacted]';

export interface TranscriptRow {
  time: string;
  speaker: string;
  text: string;
}

const lineShape = /^\[(\d{2}:\d{2}:\d{2})\] ([^:]+): (.*)$/;

// Three columns when every non-empty line starts "[hh:mm:ss] Name:"; otherwise null and the text shows as it is (D27).
export function parseTranscript(text: string): TranscriptRow[] | null {
  const lines = text.split('\n').filter((line) => line.trim() !== '');
  const rows: TranscriptRow[] = [];
  for (const line of lines) {
    const match = lineShape.exec(line);
    if (!match) return null;
    rows.push({ time: match[1], speaker: match[2], text: match[3] });
  }
  return rows.length > 0 ? rows : null;
}

const openingShape = /^(?:\[\d{2}:\d{2}:\d{2}\] )?([^:]{1,60}): (.*)$/;
const OPENING_LENGTH = 70;

// The collapsed transcript's one-line opening, from the server's preview (about its first 100 characters): "Priya Shah
// opens with “Okay, we're recording…”". A first line with no "Name:" reads "It opens with …".
export function transcriptOpening(preview: string): string {
  const first = preview.split('\n').find((line) => line.trim() !== '') ?? '';
  const match = openingShape.exec(first.trim());
  const speaker = match ? match[1] : null;
  // By code point, so an emoji or other astral character is never cut in half.
  const text = Array.from(match ? match[2] : first.trim())
    .slice(0, OPENING_LENGTH)
    .join('')
    .trimEnd();
  return `${speaker ?? 'It'} opens with “${text}…”`;
}

export interface LineChange {
  before: string;
  removed: string;
  added: string;
  after: string;
}

// The lines that differ between two texts, compared line by line, each cut down to the part that changed plus a little
// context.
export function changedLines(oldText: string, newText: string): LineChange[] {
  const oldLines = oldText.split('\n');
  const newLines = newText.split('\n');
  const changes: LineChange[] = [];
  for (let i = 0; i < Math.max(oldLines.length, newLines.length); i++) {
    const a = oldLines[i] ?? '';
    const b = newLines[i] ?? '';
    if (a === b) continue;
    let start = 0;
    while (start < a.length && start < b.length && a[start] === b[start]) start++;
    let end = 0;
    while (
      end < a.length - start &&
      end < b.length - start &&
      a[a.length - 1 - end] === b[b.length - 1 - end]
    ) {
      end++;
    }
    const context = 24;
    const from = Math.max(0, start - context);
    const prefix = a.slice(from, start);
    const suffix = a.slice(a.length - end, a.length - end + context);
    changes.push({
      before: (from > 0 ? '… ' : '') + prefix,
      removed: a.slice(start, a.length - end),
      added: b.slice(start, b.length - end),
      after: suffix + (end > context ? ' …' : ''),
    });
  }
  return changes;
}
