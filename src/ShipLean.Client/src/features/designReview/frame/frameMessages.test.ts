import { describe, expect, test } from 'vitest';
import { DESIGN_REVIEW_LIMITS, type DesignAnchor } from '@shiplean/core/api/designReview';
import anchorFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/designReview/design-anchor.json';
import {
  FRAME_MESSAGE_LIMITS,
  FRAME_MESSAGE_MAX_BYTES,
  parseFrameMessage,
  type FrameMessage,
} from './frameMessages';

const anchor: DesignAnchor = anchorFixture.whole;
const rect = { x: 12, y: 34.5, w: 200, h: 48 };
// es2022-safe stand-in for String.prototype.isWellFormed: matches a high surrogate not followed by a low one, or a stray low one.
const LONE_SURROGATE = /[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]/;

const message = (type: string, fields: Record<string, unknown> = {}) => ({
  sl: 1,
  type,
  ...fields,
});

const valid: [string, Record<string, unknown>][] = [
  ['ready', {}],
  ['choice', { q: 'D4', value: 'recommended', label: 'Collapse it into a chip' }],
  ['choice', { q: null, value: 'my own words', label: 'my own words' }],
  ['picked', { anchor, rect }],
  ['rect', { key: 'pick', rect, vh: 844 }],
  ['rect', { key: 'pick', rect: null, vh: 844 }],
  ['pins', { found: ['c-1'], missing: ['c-2', 'c-3'] }],
  ['pin', { id: 'c-1' }],
  ['scroll', { y: 120 }],
];

describe('parseFrameMessage', () => {
  test.each(valid)('parseFrameMessage_WhenA%sMessageIsValid_ShouldReturnIt', (type, fields) => {
    const data = message(type, fields);

    expect(parseFrameMessage(data)).toEqual(data);
  });

  test.each([
    ['null', null],
    ['a string', 'ready'],
    ['a number', 1],
    ['an array', [{ sl: 1, type: 'ready' }]],
    ['undefined', undefined],
  ])('parseFrameMessage_WhenTheDataIsNot%sObject_ShouldReturnNull', (_name, data) => {
    expect(parseFrameMessage(data)).toBeNull();
  });

  test.each([
    ['missing', undefined],
    ['2', 2],
    ['the string "1"', '1'],
    ['true', true],
  ])('parseFrameMessage_WhenSlIs%s_ShouldReturnNull', (_name, sl) => {
    expect(parseFrameMessage({ sl, type: 'ready' })).toBeNull();
  });

  test.each([
    ['an unknown type', 'answers'],
    ['a parent-only type', 'goto'],
    ['an empty type', ''],
    ['a different case', 'Ready'],
  ])('parseFrameMessage_WhenTheTypeIs%s_ShouldReturnNull', (_name, type) => {
    expect(parseFrameMessage(message(type))).toBeNull();
  });

  test('parseFrameMessage_WhenTheTypeIsNotAString_ShouldReturnNull', () => {
    expect(parseFrameMessage({ sl: 1, type: 7 })).toBeNull();
  });

  test.each([
    ['choice with a numeric value', 'choice', { q: null, value: 3, label: 'x' }],
    ['choice with no label', 'choice', { q: null, value: 'x' }],
    ['choice with a numeric q', 'choice', { q: 4, value: 'x', label: 'x' }],
    ['choice with an undefined q', 'choice', { value: 'x', label: 'x' }],
    ['picked with no anchor', 'picked', { rect }],
    ['picked with no rect', 'picked', { anchor }],
    ['picked with a null rect', 'picked', { anchor, rect: null }],
    ['picked with a rect missing h', 'picked', { anchor, rect: { x: 1, y: 2, w: 3 } }],
    ['picked with a string in the rect', 'picked', { anchor, rect: { ...rect, x: '1' } }],
    ['picked with a NaN in the rect', 'picked', { anchor, rect: { ...rect, w: Number.NaN } }],
    ['picked with an infinite rect', 'picked', { anchor, rect: { ...rect, h: Infinity } }],
    ['picked with a numeric selector', 'picked', { anchor: { ...anchor, selector: 4 }, rect }],
    ['picked with a numeric quote', 'picked', { anchor: { ...anchor, quote: 4 }, rect }],
    ['picked with no snippet', 'picked', { anchor: { ...anchor, snippet: undefined }, rect }],
    ['picked with a numeric name', 'picked', { anchor: { ...anchor, name: 4 }, rect }],
    [
      'picked with a fractional textStart',
      'picked',
      { anchor: { ...anchor, textStart: 1.5 }, rect },
    ],
    ['picked with a negative textEnd', 'picked', { anchor: { ...anchor, textEnd: -1 }, rect }],
    ['picked with a string textStart', 'picked', { anchor: { ...anchor, textStart: '1' }, rect }],
    ['rect with no key', 'rect', { rect, vh: 1 }],
    ['rect with no vh', 'rect', { key: 'k', rect }],
    ['rect with a string vh', 'rect', { key: 'k', rect, vh: '1' }],
    ['rect with an absent rect', 'rect', { key: 'k', vh: 1 }],
    ['rect with a bad rect', 'rect', { key: 'k', rect: { x: 1 }, vh: 1 }],
    ['pins with a missing list', 'pins', { found: [] }],
    ['pins with a non-array list', 'pins', { found: 'c-1', missing: [] }],
    ['pins with a non-string id', 'pins', { found: [1], missing: [] }],
    ['pin with a numeric id', 'pin', { id: 4 }],
    ['scroll with a string y', 'scroll', { y: '4' }],
    ['scroll with a NaN y', 'scroll', { y: Number.NaN }],
    ['scroll with no y', 'scroll', {}],
  ])('parseFrameMessage_When%s_ShouldReturnNull', (_name, type, fields) => {
    expect(parseFrameMessage(message(type, fields))).toBeNull();
  });

  test('parseFrameMessage_WhenTheJsonIsOver16Kb_ShouldReturnNull', () => {
    const data = message('choice', {
      q: null,
      value: 'a'.repeat(FRAME_MESSAGE_MAX_BYTES + 10),
      label: 'x',
    });

    expect(JSON.stringify(data).length).toBeGreaterThan(FRAME_MESSAGE_MAX_BYTES);
    expect(parseFrameMessage(data)).toBeNull();
  });

  test('parseFrameMessage_WhenTheJsonIsOver16KbOnlyInBytes_ShouldReturnNull', () => {
    // 6,000 three-byte characters are 6,000 string characters but 18,000 UTF-8 bytes, so the string is under 16 KB of characters but the size check counts bytes.
    const data = message('choice', { q: null, value: '€'.repeat(6000), label: 'x' });

    expect(JSON.stringify(data).length).toBeLessThan(FRAME_MESSAGE_MAX_BYTES);
    expect(parseFrameMessage(data)).toBeNull();
  });

  test('parseFrameMessage_WhenTheJsonIsJustUnder16Kb_ShouldReturnIt', () => {
    const fixed = JSON.stringify(message('choice', { q: null, value: '', label: 'x' })).length;
    const data = message('choice', {
      q: null,
      value: 'a'.repeat(FRAME_MESSAGE_MAX_BYTES - fixed),
      label: 'x',
    });

    expect(parseFrameMessage(data)).toMatchObject({ type: 'choice' });
  });

  test('parseFrameMessage_WhenTheDataCannotBeSerialised_ShouldReturnNull', () => {
    const cyclic: Record<string, unknown> = { sl: 1, type: 'ready' };
    cyclic.self = cyclic;

    expect(parseFrameMessage(cyclic)).toBeNull();
  });

  describe('limits', () => {
    const over = (limit: number) => 'y'.repeat(limit + 50);

    test('parseFrameMessage_WhenTheSelectorIsTooLong_ShouldCutItTo1000', () => {
      const got = parseFrameMessage(
        message('picked', {
          anchor: { ...anchor, selector: over(DESIGN_REVIEW_LIMITS.selector) },
          rect,
        }),
      ) as Extract<FrameMessage, { type: 'picked' }>;

      expect(got.anchor.selector).toHaveLength(1000);
    });

    test('parseFrameMessage_WhenTheNameIsTooLong_ShouldCutItTo200', () => {
      const got = parseFrameMessage(
        message('picked', { anchor: { ...anchor, name: over(DESIGN_REVIEW_LIMITS.name) }, rect }),
      ) as Extract<FrameMessage, { type: 'picked' }>;

      expect(got.anchor.name).toHaveLength(200);
    });

    test('parseFrameMessage_WhenTheQuoteIsTooLong_ShouldCutItTo500', () => {
      const got = parseFrameMessage(
        message('picked', { anchor: { ...anchor, quote: over(DESIGN_REVIEW_LIMITS.quote) }, rect }),
      ) as Extract<FrameMessage, { type: 'picked' }>;

      expect(got.anchor.quote).toHaveLength(500);
    });

    test('parseFrameMessage_WhenTheSnippetIsTooLong_ShouldCutItTo2000', () => {
      const got = parseFrameMessage(
        message('picked', {
          anchor: { ...anchor, snippet: over(DESIGN_REVIEW_LIMITS.snippet) },
          rect,
        }),
      ) as Extract<FrameMessage, { type: 'picked' }>;

      expect(got.anchor.snippet).toHaveLength(2000);
    });

    test('parseFrameMessage_WhenAChoiceLabelIsTooLong_ShouldCutIt', () => {
      const got = parseFrameMessage(
        message('choice', { q: 'D4', value: 'v', label: over(FRAME_MESSAGE_LIMITS.choiceLabel) }),
      ) as Extract<FrameMessage, { type: 'choice' }>;

      expect(got.label).toHaveLength(FRAME_MESSAGE_LIMITS.choiceLabel);
    });

    test('parseFrameMessage_WhenAChoiceValueIsTooLong_ShouldCutIt', () => {
      const got = parseFrameMessage(
        message('choice', { q: null, value: over(FRAME_MESSAGE_LIMITS.choiceValue), label: 'x' }),
      ) as Extract<FrameMessage, { type: 'choice' }>;

      expect(got.value).toHaveLength(FRAME_MESSAGE_LIMITS.choiceValue);
    });

    test('parseFrameMessage_WhenTheCutFallsInsideASurrogatePair_ShouldNotLeaveALoneSurrogate', () => {
      const limit = FRAME_MESSAGE_LIMITS.choiceLabel;
      const label = 'a'.repeat(limit - 1) + '\u{1F600}';
      const got = parseFrameMessage(message('choice', { q: null, value: 'v', label })) as Extract<
        FrameMessage,
        { type: 'choice' }
      >;

      expect(got.label).toBe('a'.repeat(limit - 1));
      expect(LONE_SURROGATE.test(got.label)).toBe(false);
    });

    test('parseFrameMessage_WhenAChoiceQuestionIsTooLong_ShouldCutIt', () => {
      const got = parseFrameMessage(
        message('choice', { q: over(DESIGN_REVIEW_LIMITS.name), value: 'v', label: 'x' }),
      ) as Extract<FrameMessage, { type: 'choice' }>;

      expect(got.q).toHaveLength(DESIGN_REVIEW_LIMITS.name);
    });

    test('parseFrameMessage_WhenAPinListIsTooLong_ShouldKeepTheFirst200', () => {
      const ids = Array.from({ length: 260 }, (_, i) => `c${i}`);

      const got = parseFrameMessage(message('pins', { found: ids, missing: [] })) as Extract<
        FrameMessage,
        { type: 'pins' }
      >;

      expect(got.found).toHaveLength(DESIGN_REVIEW_LIMITS.batchItems);
      expect(got.found[199]).toBe('c199');
    });

    test('parseFrameMessage_WhenACommentIdIsTooLong_ShouldCutIt', () => {
      const got = parseFrameMessage(
        message('pin', { id: over(FRAME_MESSAGE_LIMITS.commentId) }),
      ) as Extract<FrameMessage, { type: 'pin' }>;

      expect(got.id).toHaveLength(FRAME_MESSAGE_LIMITS.commentId);
    });

    test('parseFrameMessage_WhenATrackKeyIsTooLong_ShouldCutIt', () => {
      const got = parseFrameMessage(
        message('rect', { key: over(FRAME_MESSAGE_LIMITS.trackKey), rect: null, vh: 1 }),
      ) as Extract<FrameMessage, { type: 'rect' }>;

      expect(got.key).toHaveLength(FRAME_MESSAGE_LIMITS.trackKey);
    });

    test('parseFrameMessage_WhenAFieldIsExactlyAtItsLimit_ShouldKeepItWhole', () => {
      const quote = 'q'.repeat(DESIGN_REVIEW_LIMITS.quote);

      const got = parseFrameMessage(
        message('picked', { anchor: { ...anchor, quote }, rect }),
      ) as Extract<FrameMessage, { type: 'picked' }>;

      expect(got.anchor.quote).toBe(quote);
    });
  });

  test('parseFrameMessage_WhenAMessageCarriesExtraFields_ShouldDropThem', () => {
    const got = parseFrameMessage({
      ...message('pin', { id: 'c-1' }),
      html: '<img src=x onerror=alert(1)>',
      token: 'secret',
    });

    expect(got).toEqual({ sl: 1, type: 'pin', id: 'c-1' });
  });

  test('parseFrameMessage_WhenAnAnchorCarriesExtraFields_ShouldDropThem', () => {
    const got = parseFrameMessage(
      message('picked', { anchor: { ...anchor, html: '<b>x</b>' }, rect: { ...rect, extra: 1 } }),
    );

    expect(got).toEqual({ sl: 1, type: 'picked', anchor, rect });
  });

  test('parseFrameMessage_WhenTheAnchorIsTheLongFixture_ShouldKeepAll500QuoteCharacters', () => {
    const got = parseFrameMessage(message('picked', { anchor, rect })) as Extract<
      FrameMessage,
      { type: 'picked' }
    >;

    expect(got.anchor.quote).toHaveLength(500);
    expect(got.anchor.name).toBe('Capacity summary');
  });
});

describe('LONE_SURROGATE', () => {
  test('LoneSurrogate_WhenPresent_ShouldMatch', () => {
    expect(LONE_SURROGATE.test('a\uD83D')).toBe(true);
    expect(LONE_SURROGATE.test('\uDE00b')).toBe(true);
    expect(LONE_SURROGATE.test('a\u{1F600}')).toBe(false);
  });
});
