import { expect, test } from 'vitest';
import { formatTokens } from './format';

test.each<[number, string]>([
  [950, '950'],
  [1_234, '1.23k'],
  [18_200, '18.2k'],
  [999_990, '1m'],
  [2_700_000, '2.7m'],
])('formatTokens_When%d_ShouldWrite%s', (tokens, text) => {
  expect(formatTokens(tokens)).toBe(text);
});

test('formatTokens_WhenNull_ShouldWriteADash', () => {
  expect(formatTokens(null)).toBe('—');
});
