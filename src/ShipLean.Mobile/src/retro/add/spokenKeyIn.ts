// Pure: the item key in a dictated note, as the speech engine writes it ("ship 906", "ship nine oh six"). The
// project's key can be an English word ("we ship 3 times a week"), so a number after it is not enough: when it is
// unclear the answer is null, and the person is asked to name the item.
import { isNumberWord, readSpokenKey } from '../../voice/resolve/spokenKey';

// "item ship 12" names an item whatever the number.
const ITEM_WORDS = new Set(['item', 'story', 'bug', 'task', 'ticket', 'feature', 'epic']);

// "on ship 906" points at something. A number under 100 is too often a plain count for these to decide it.
const POINTING_WORDS = new Set([
  'on',
  'about',
  'for',
  'in',
  'of',
  'with',
  'from',
  'after',
  'before',
  'the',
]);

const SPANS = ['day', 'week', 'month', 'sprint', 'release', 'quarter', 'year'];

const isSingleDigitWord = (text: string): boolean =>
  [
    'oh',
    'o',
    'zero',
    'one',
    'two',
    'three',
    'four',
    'five',
    'six',
    'seven',
    'eight',
    'nine',
  ].includes(text);

// After the number these make it an amount: "ship 100 percent", "ship 200 times".
const COUNTED = new Set([
  ...SPANS.map((s) => `${s}s`),
  'times',
  'time',
  'percent',
  '%',
  'hundred',
  'thousand',
  'million',
  'hours',
  'minutes',
  'seconds',
  'features',
  'stories',
  'bugs',
  'tasks',
  'tickets',
  'items',
  'things',
  'changes',
  'builds',
  'deploys',
  'emails',
  'lines',
  'more',
  'of',
  'or',
]);

interface Word {
  text: string;
  // Punctuation follows it, so what comes next starts a new clause.
  ends: boolean;
}

const wordsOf = (note: string): Word[] =>
  note
    .toLowerCase()
    .split(/\s+/)
    .filter((raw) => raw !== '')
    .map((raw) => ({
      text: raw.replace(/^["'“‘([]+|[.,:;!?…"'”’)\]]+$/g, '').replace(/['’]s$/, ''),
      ends: /[.,:;!?…]["'”’)\]]*$/.test(raw),
    }));

// "906" or "sixty-six". "100-200" is a range, not one number.
const isNumber = (text: string): boolean =>
  /^\d+$/.test(text) || text.split('-').every((part) => !/\d/.test(part) && isNumberWord(part));

// The words of the number starting at `from`, up to the first that is no part of it or that ends the clause.
function numberAt(words: Word[], from: number): string[] {
  const run: string[] = [];
  for (let i = from; i < words.length; i++) {
    const { text, ends } = words[i];
    const joins =
      text === 'and' && run.at(-1) === 'hundred' && isNumber(words[i + 1]?.text ?? 'none');
    if (!joins && !isNumber(text)) break;
    run.push(text);
    if (ends) break;
  }
  return run;
}

// "906 2", "nine oh six oh" and "nine oh six one test" may or may not be one number. "ninety one" is one.
function isUnclear(run: string[], next: string): boolean {
  if (run.length > 1 && run.some((w) => /\d/.test(w))) return true;
  const [before, last] = [run.at(-2) ?? '', run.at(-1)];
  if (last === 'oh' || last === 'o') return true;
  return next !== '' && last === 'one' && isSingleDigitWord(before);
}

function isAmount(next: string, afterNext: string): boolean {
  if (COUNTED.has(next) || next === 'per') return true;
  return ['a', 'an', 'each', 'every'].includes(next) && SPANS.includes(afterNext);
}

export function spokenKeyIn(note: string, projectKey: string): string | null {
  const key = projectKey.toLowerCase();
  const words = wordsOf(note);
  for (let i = 0; i < words.length; i++) {
    const word = words[i];
    // "SHIP906" is written as one, so it is a key wherever it stands.
    if (word.text.startsWith(key) && /^\d+$/.test(word.text.slice(key.length)))
      return readSpokenKey(word.text);
    if (word.text !== key || word.ends) continue;

    // "ship dash 906": saying the dash says it is a key.
    const dashed = ['dash', 'hyphen'].includes(words[i + 1]?.text ?? '');
    const from = i + (dashed ? 2 : 1);
    const run = numberAt(words, from);
    if (run.length === 0) continue;
    const end = from + run.length - 1;
    const clauseEnds = words[end].ends;
    const next = clauseEnds ? '' : (words[end + 1]?.text ?? '');
    if (isUnclear(run, next)) continue;
    const said = readSpokenKey(`${key} ${run.join(' ')}`);
    if (said === null) continue;
    if (dashed) return said;
    if (isAmount(next, words[end + 2]?.text ?? '')) continue;

    const before = i === 0 || words[i - 1].ends ? null : words[i - 1].text;
    const digits = said.length - key.length - 1;
    if (before !== null && ITEM_WORDS.has(before)) return said;
    if ((before === null || POINTING_WORDS.has(before)) && digits >= 3) return said;
  }
  return null;
}
