import { expect, test } from 'vitest';
import { limitText, progressText, tooLargeText, uploadStart, uploadStep } from './uploadText';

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

test('uploadStart_WhenTheFileHasBytes_ShouldShowZeroOfItsSize', () => {
  expect(uploadStart(300)).toEqual({ progress: { sent: 0, total: 300 }, saving: false });
});

test('uploadStart_WhenTheFileIsEmpty_ShouldGoStraightToSavingWithNoBar', () => {
  expect(uploadStart(0)).toEqual({ progress: null, saving: true });
});

test('uploadStep_WhenTheBrowserReportsATotal_ShouldUseIt', () => {
  expect(uploadStep(150, 400, 300)).toEqual({ progress: { sent: 150, total: 400 }, saving: false });
});

test('uploadStep_WhenTheTotalIsZero_ShouldFallBackToTheFileSize', () => {
  expect(uploadStep(100, 0, 300)).toEqual({ progress: { sent: 100, total: 300 }, saving: false });
});

test('uploadStep_WhenTheTotalIsNegative_ShouldFallBackToTheFileSize', () => {
  expect(uploadStep(100, -1, 300)).toEqual({ progress: { sent: 100, total: 300 }, saving: false });
});

test('uploadStep_WhenEveryByteIsSent_ShouldSwitchToSaving', () => {
  expect(uploadStep(400, 400, 300)).toEqual({ progress: { sent: 400, total: 400 }, saving: true });
});

test('uploadStep_WhenMoreIsReportedThanTheTotal_ShouldStopAtTheTotal', () => {
  expect(uploadStep(500, 400, 300)).toEqual({ progress: { sent: 400, total: 400 }, saving: true });
});

test('uploadStep_WhenTheTotalIsZeroAndSoIsTheFile_ShouldNotSwitchOrShowABar', () => {
  expect(uploadStep(0, 0, 0)).toEqual({ progress: null, saving: false });
});

test('uploadStep_WhenNothingIsSentYet_ShouldNotSwitchToSaving', () => {
  expect(uploadStep(0, 400, 300)).toEqual({ progress: { sent: 0, total: 400 }, saving: false });
});
