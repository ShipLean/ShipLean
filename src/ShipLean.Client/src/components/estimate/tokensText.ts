import { formatTokens, parseTokens } from '@shiplean/core/tokens';

/** A number to edit: short (60k) when that reads back the same, else every digit, so that editing never rounds it. */
export function tokensText(value: number | null): string {
  if (value === null) return '';
  const short = formatTokens(value);
  const back = parseTokens(short);
  return back.ok && back.value === value ? short : String(value);
}
