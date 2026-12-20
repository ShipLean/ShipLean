import { expect, test } from 'vitest';
import { guessAsset } from './assetGuess';

test.each([
  ['ship-it-lean.mp3', 'audio/mpeg', 'Ship it lean', 'music'],
  ['my_logo.SVG', 'image/svg+xml', 'My logo', 'logo'],
  ['end-card.png', 'image/png', 'End card', 'image'],
  ['Inter.woff2', 'font/woff2', 'Inter', 'font'],
  ['demo.mov', 'video/quicktime', 'Demo', 'clip'],
  ['narrator.safetensors', 'application/octet-stream', 'Narrator', 'voice'],
  ['notes.pdf', 'application/pdf', 'Notes', 'other'],
  ['.mp3', 'audio/mpeg', '', 'music'],
] as const)('guessAsset_With%s_ShouldGuessTheNameAndKind', (fileName, type, name, kind) => {
  expect(guessAsset(fileName, type)).toEqual({ name, kind });
});

test.each([
  ['ship-it-lean.MP3', 'Ship it lean', 'music'],
  ['Inter.woff2', 'Inter', 'font'],
  ['demo.mov', 'Demo', 'clip'],
  ['narrator.safetensors', 'Narrator', 'voice'],
  ['end-card.PNG', 'End card', 'image'],
  ['brand-LOGO.svg', 'Brand LOGO', 'logo'],
  ['notes.pdf', 'Notes', 'other'],
  ['README', 'README', 'other'],
] as const)(
  'guessAsset_WhenTheBrowserLeavesTheTypeEmpty_ShouldUseTheExtensionOf%s',
  (fileName, name, kind) => {
    expect(guessAsset(fileName, '')).toEqual({ name, kind });
  },
);

test('guessAsset_WhenTheTypeIsTheGenericBinaryOne_ShouldUseTheExtension', () => {
  expect(guessAsset('bed.wav', 'application/octet-stream').kind).toBe('music');
});

test('guessAsset_WhenTheTypeAndTheExtensionDisagree_ShouldTrustTheType', () => {
  expect(guessAsset('track.bin', 'audio/mpeg').kind).toBe('music');
});

test('guessAsset_WhenTheNameHasLogoButIsNotAPicture_ShouldNotGuessLogo', () => {
  expect(guessAsset('logo-sting.mp3', 'audio/mpeg').kind).toBe('music');
});

test('guessAsset_WhenTheNameIsVeryLong_ShouldCutItToTheLimit', () => {
  expect(guessAsset(`${'a'.repeat(200)}.mp3`, 'audio/mpeg').name).toHaveLength(120);
});

test('guessAsset_WhenSeparatorsRepeat_ShouldJoinWithSingleSpaces', () => {
  expect(guessAsset('--end__card--.png', 'image/png').name).toBe('End card');
});
