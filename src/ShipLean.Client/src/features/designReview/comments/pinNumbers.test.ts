import { describe, expect, it } from 'vitest';
import { pinNumber } from './pinNumbers';

describe('pinNumber', () => {
  const comments = [{ id: 'a' }, { id: 'b' }, { id: 'c' }];

  it('is the position plus one', () => {
    expect(pinNumber(comments, 'a')).toBe(1);
    expect(pinNumber(comments, 'c')).toBe(3);
  });

  it('is 0 for a comment that is not there', () => {
    expect(pinNumber(comments, 'x')).toBe(0);
  });
});
