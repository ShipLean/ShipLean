import { describe, expect, it } from 'vitest';
import { languageLabel } from './language';

describe('languageLabel', () => {
  it.each([
    ['stage.py', 'Python'],
    ['recording-clips.md', 'Markdown'],
    ['Recording-Clips.MD', 'Markdown'],
    ['run.sh', 'Shell'],
  ])('LanguageLabel_WhenExtensionIsKnown_ShouldNameIt: %s', (name, label) => {
    expect(languageLabel(name)).toBe(label);
  });

  it.each(['notes.txt', 'data.zzz', 'README', 'py', ''])(
    'LanguageLabel_WhenExtensionIsUnknown_ShouldSayText: %s',
    (name) => {
      expect(languageLabel(name)).toBe('Text');
    },
  );
});
