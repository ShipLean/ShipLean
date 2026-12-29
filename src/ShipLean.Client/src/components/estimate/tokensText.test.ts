import { describe, expect, it } from 'vitest';
import { tokensText } from './tokensText';

describe('tokensText', () => {
  it('writes a number short when that reads back the same', () => {
    expect(tokensText(60_000)).toBe('60k');
    expect(tokensText(1_250_000)).toBe('1.25m');
    expect(tokensText(850)).toBe('850');
  });

  it('writes every digit when the short form would round it', () => {
    expect(tokensText(123_456)).toBe('123456');
    expect(tokensText(1_234)).toBe('1234');
  });

  it('writes nothing for no estimate', () => {
    expect(tokensText(null)).toBe('');
  });
});
