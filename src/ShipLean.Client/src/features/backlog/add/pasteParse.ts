import type { EstimateUnit } from '@shiplean/core/api/estimates';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import { parseTokens } from '@shiplean/core/tokens';

/** One pasted line, as the review grid shows it. A task belongs to the nearest item above it. */
export interface PasteRow {
  /** The line's place among the lines kept, stable while rows are left out. */
  id: number;
  kind: 'item' | 'task';
  type: WorkItemTypeId;
  title: string;
  /** The estimate as typed or pasted: points, or tokens in a token project. Valid when `pointsError` says nothing. */
  points: string;
  /** An indented line with no item above it, made an item. */
  promoted: boolean;
}

const COLUMNS = /\t| {2,}/;
const POINTS = /^\d+(\.\d+)?$/;
const INLINE_POINTS = /\(\s*(\d+(?:\.\d+)?)\s*pts?\s*\)\s*$/i;
// In tokens only a k or m number is read off a title: a plain one is part of it, and so is "2b" in "phase 2b".
const INLINE_TOKENS = /\s+(\d[\d.,]*[km])$/i;

/** Null when `points` is empty or a value of the unit; otherwise the reason. */
export function pointsError(points: string, unit: EstimateUnit = 'points'): string | null {
  if (unit === 'tokens') return parseTokens(points).ok ? null : 'Write tokens, such as 60k';
  const text = points.trim();
  return text === '' || POINTS.test(text) ? null : 'Points must be a number';
}

/** The number a valid points text stands for, null when it is empty. */
export function pointsValue(points: string): number | null {
  const text = points.trim();
  return POINTS.test(text) ? Number(text) : null;
}

/** What a row's estimate is sent as: its points, or in a token project its tokens and no points. */
export function estimateFields(
  text: string,
  unit: EstimateUnit,
): { points: number | null; estimateTokens?: number | null } {
  if (unit === 'points') return { points: pointsValue(text) };
  const parsed = parseTokens(text);
  return { points: null, estimateTokens: parsed.ok ? parsed.value : null };
}

/** How many non-blank lines a paste has. */
export function lineCount(text: string): number {
  return text.split(/\r?\n/).filter((line) => line.trim() !== '').length;
}

/**
 * Reads pasted text into rows, in pasted order. Pure, and it keeps every non-blank line.
 * Columns are split by a tab or two spaces; the first is the title and the first non-empty one after it is the points.
 * `defaultType` is the type of an item with no `bug:` prefix.
 */
export function parsePaste(
  text: string,
  defaultType: WorkItemTypeId = 'story',
  unit: EstimateUnit = 'points',
): PasteRow[] {
  const rows: PasteRow[] = [];
  let haveItem = false;
  for (const line of text.split(/\r?\n/)) {
    if (line.trim() === '') continue;
    const indented = /^(\t| {2,})/.test(line);
    const [first = '', ...rest] = line.trim().split(COLUMNS);
    let title = first.replace(/^[-*]\s+/, '').trim();
    let points = rest.find((cell) => cell.trim() !== '')?.trim() ?? '';
    // A number column wins: then the whole first cell is the title.
    const inline =
      unit === 'points'
        ? INLINE_POINTS.exec(title)
        : points === ''
          ? INLINE_TOKENS.exec(title)
          : null;
    if (inline) {
      points = inline[1];
      title = title.slice(0, inline.index).trim();
    }
    const isTask = indented && haveItem;
    let type: WorkItemTypeId = 'task';
    if (!isTask) {
      type = defaultType;
      const bug = /^bug:\s*/i.exec(title);
      if (bug) {
        type = 'bug';
        title = title.slice(bug[0].length).trim();
      }
      haveItem = true;
    }
    rows.push({
      id: rows.length,
      kind: isTask ? 'task' : 'item',
      type,
      title,
      points,
      promoted: indented && !isTask,
    });
  }
  return rows;
}
