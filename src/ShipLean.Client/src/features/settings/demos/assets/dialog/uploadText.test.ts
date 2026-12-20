import { expect, test } from 'vitest';
import { limitText, progressText, tooLargeText } from './uploadText';

const MB = 1024 * 1024;

test('progressText_WhenBothAreInMegabytes_ShouldNameTheUnitOnce', () => {
  expect(progressText(5 * MB, 8.1 * MB)).toBe('5.0 of 8.1 MB');
});

test('progressText_WhenTheStartIsUnderAMegabyte_ShouldShowItInMegabytes', () => {
  expect(progressText(0.5 * MB, 8.1 * MB)).toBe('0.5 of 8.1 MB');
});

test('progressText_WhenNothingIsSent_ShouldShowZero', () => {
  expect(progressText(0, 8.1 * MB)).toBe('0.0 of 8.1 MB');
});

test('progressText_WhenTheWholeFileIsUnderAMegabyte_ShouldUseKilobytes', () => {
  expect(progressText(100 * 1024, 300 * 1024)).toBe('100 of 300 KB');
});

test('progressText_WhenTheWholeFileIsUnderAKilobyte_ShouldUseBytes', () => {
  expect(progressText(10, 900)).toBe('10 of 900 B');
});

test('progressText_WhenNothingIsSentOfAFileInKilobytes_ShouldShowZeroOfIt', () => {
  expect(progressText(0, 300 * 1024)).toBe('0 of 300 KB');
});

test('limitText_WhenTheLimitIsWholeMegabytes_ShouldDropTheDecimal', () => {
  expect(limitText(25 * MB)).toBe('25 MB');
});

test('limitText_WhenTheLimitIsNotWhole_ShouldKeepOneDecimal', () => {
  expect(limitText(1.5 * MB)).toBe('1.5 MB');
});

test('tooLargeText_WhenTheFileIsAnMp3_ShouldOnlyGiveTheLimit', () => {
  expect(tooLargeText(25 * MB, false)).toBe('An asset can be at most 25 MB.');
});

test('tooLargeText_WhenTheFileIsAnotherSound_ShouldAskForAnMp3', () => {
  expect(tooLargeText(25 * MB, true)).toBe(
    'An asset can be at most 25 MB. Save the track as an MP3 and try again.',
  );
});
