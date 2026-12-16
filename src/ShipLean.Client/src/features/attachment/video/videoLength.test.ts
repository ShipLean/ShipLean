import { describe, expect, it } from 'vitest';
import { videoExtension, videoLength } from './videoLength';

describe('videoLength', () => {
  it.each([
    [0, '0:00'],
    [8.4, '0:08'],
    [134, '2:14'],
    [3599.9, '59:59'],
    [3600, '1:00:00'],
    [3725, '1:02:05'],
  ])('videoLength_When%sSeconds_ShouldBe%s', (seconds, expected) => {
    expect(videoLength(seconds)).toBe(expected);
  });

  it('videoLength_WhenUnknown_ShouldBeADash', () => {
    expect(videoLength(null)).toBe('—');
    expect(videoLength(Number.NaN)).toBe('—');
    expect(videoLength(Number.POSITIVE_INFINITY)).toBe('—');
  });

  it('videoExtension_WhenNamed_ShouldBeUpperCase', () => {
    expect(videoExtension('checkout.walkthrough.mov')).toBe('MOV');
    expect(videoExtension('noext')).toBe('VIDEO');
  });
});
