import { expect, test } from 'vitest';
import cases from '../../ShipLean.TestSupport/DtoFixtures/estimates/token-format-cases.json';
import { formatTokens, parseTokens } from './tokens';

const formatted = cases.format as [number, string][];

test.each(formatted)('formatTokens_When%d_ShouldWrite%s', (tokens, text) => {
  expect(formatTokens(tokens)).toBe(text);
});

test.each(cases.parse)('parseTokens_When"$text"_ShouldReadAsTheCaseSays', ({ text, ...want }) => {
  expect(parseTokens(text)).toEqual(want);
});

test.each(formatted)('parseTokens_WhenFormatted%d_ShouldFormatTheSame', (tokens) => {
  const text = formatTokens(tokens);
  const read = parseTokens(text);
  expect(read.ok && read.value !== null && formatTokens(read.value)).toBe(text);
});
