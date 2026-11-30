import { describe, expect, it } from 'vitest';
import { transcriptOpening } from './transcriptText';

describe('transcriptOpening', () => {
  it('Opening_WhenTheLineStartsWithASpeaker_ShouldNameThem', () => {
    expect(transcriptOpening("[00:00:04] Priya Shah: Okay, we're recording.")).toBe(
      "Priya Shah opens with “Okay, we're recording.…”",
    );
  });

  it('Opening_WhenTheCutFallsInsideAnEmoji_ShouldKeepTheWholeCharacter', () => {
    const text = `${'a'.repeat(69)}😀 and more`;
    const opening = transcriptOpening(`Sam: ${text}`);
    expect(opening).toBe(`Sam opens with “${'a'.repeat(69)}😀…”`);
    expect(opening).not.toContain('�');
    expect(/[\uD800-\uDBFF](?![\uDC00-\uDFFF])/.test(opening)).toBe(false);
  });

  it('Opening_WhenTheFirstLineHasNoSpeaker_ShouldSayIt', () => {
    expect(transcriptOpening('\n  plain words here')).toBe('It opens with “plain words here…”');
  });
});
