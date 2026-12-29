// How a number of tokens is written and read (SHIP-177 contract C4). C# twin: ShipLean.Core.TokenFormat; both run
// DtoFixtures/estimates/token-format-cases.json.

/** The largest estimate the store takes. */
const MAX_TOKENS = 999_000_000_000_000;

/** Each suffix and the number of zeros it stands for, largest first. */
const SUFFIXES = [
  ['t', 12],
  ['b', 9],
  ['m', 6],
  ['k', 3],
] as const;

/** At most three significant digits, half rounding away from zero: 850, 12.4k, 1.25m. */
export function formatTokens(tokens: number): string {
  // Rounding in whole numbers first, so that 999,950 becomes 1m and not 1000k.
  const step = 10 ** Math.max(0, String(tokens).length - 3);
  const rounded = Math.floor((tokens + step / 2) / step) * step;
  for (const [suffix, zeros] of SUFFIXES) {
    const unit = 10 ** zeros;
    if (rounded >= unit) return `${rounded / unit}${suffix}`;
  }
  return String(rounded);
}

export type ParsedTokens = { ok: true; value: number | null } | { ok: false };

/**
 * Empty is null (not estimated); anything that isn't a whole number of tokens up to the limit is refused. A comma only groups
 * thousands: 1,5k is refused, because reading it as 15k would be ten times what someone who writes decimal commas meant.
 */
export function parseTokens(text: string): ParsedTokens {
  if (text.trim() === '') return { ok: true, value: null };

  const match = /^(\d{1,3}(?:,\d{3})+|\d+)(?:\.(\d+))?\s*([kmbt])?$/i.exec(text.trim());
  if (match === null) return { ok: false };

  const [, whole, fraction = '', suffix = ''] = match;
  const zeros = SUFFIXES.find(([s]) => s === suffix.toLowerCase())?.[1] ?? 0;
  // The digits are shifted as text: multiplying 1.005 by 1000 would not give exactly 1005.
  const decimals = fraction.replace(/0+$/, '');
  if (decimals.length > zeros) return { ok: false };

  const value = Number(whole.replaceAll(',', '') + decimals.padEnd(zeros, '0'));
  return value > MAX_TOKENS ? { ok: false } : { ok: true, value };
}
