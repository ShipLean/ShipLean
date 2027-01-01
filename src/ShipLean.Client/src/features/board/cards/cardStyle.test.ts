import { describe, expect, it } from 'vitest';
import type { StyleRuleJson } from '@shiplean/core/api/persisted';
import { pointsText, ruleCardStyle, ruleTitleStyle, tagStyle, visibleRollups } from './cardStyle';

const rule = (overrides: Partial<StyleRuleJson>): StyleRuleJson => ({
  id: 'r1',
  name: 'Blocked',
  enabled: true,
  colour: 'danger',
  bold: false,
  italic: false,
  underline: false,
  criteria: { match: 'all', clauses: [] },
  ...overrides,
});

describe('cardStyle', () => {
  it('ruleCardStyle_WhenRuleHasColour_ShouldTintFromThatToken', () => {
    expect(ruleCardStyle(rule({}))).toEqual({
      '--sheet-tint':
        'color-mix(in srgb, var(--color-danger) 9%, var(--paper, var(--color-surface)))',
      '--sheet-edge':
        'color-mix(in srgb, var(--color-danger) 40%, var(--paper-edge, var(--color-border)))',
      '--sheet-bar': 'inset 3px 0 0 var(--color-danger)',
    });
    expect(ruleCardStyle(rule({ colour: 'purple' }))).toMatchObject({
      '--sheet-bar': 'inset 3px 0 0 var(--color-purple)',
    });
  });

  it('ruleCardStyle_WhenTintPercentGiven_ShouldUseItForTheTint', () => {
    expect(ruleCardStyle(rule({}), 12)).toMatchObject({
      '--sheet-tint':
        'color-mix(in srgb, var(--color-danger) 12%, var(--paper, var(--color-surface)))',
    });
  });

  it('ruleCardStyle_WhenNoRuleOrNoColour_ShouldNotTint', () => {
    expect(ruleCardStyle(null)).toBeUndefined();
    expect(ruleCardStyle(rule({ colour: null }))).toBeUndefined();
  });

  it('ruleTitleStyle_WhenBoldItalicUnderline_ShouldSetEach', () => {
    const style = ruleTitleStyle(rule({ bold: true, italic: true, underline: true }));
    expect(style).toMatchObject({ fontStyle: 'italic', textDecoration: 'underline' });
    expect(style?.fontWeight).toBe('var(--weight-semibold)');
  });

  it('tagStyle_WhenNoColour_ShouldUseTheNeutralSurface', () => {
    expect(tagStyle(null).background).toBe('var(--color-surface-2)');
    expect(tagStyle('ok').background).toContain('var(--color-ok)');
  });

  it('visibleRollups_WhenAnnotationOff_ShouldDropThatType', () => {
    const rollups = [
      { type: 'story', open: 1, closed: 2, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
      { type: 'task', open: 1, closed: 0, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
      { type: 'feature', open: 0, closed: 1, inCurrentSprint: 0, inOtherSprint: 0, inProgress: 0 },
    ] as const;
    const shown = visibleRollups([...rollups], {
      tasks: false,
      stories: true,
      bugs: false,
      features: true,
    });
    expect(shown.map((r) => r.type)).toEqual(['story', 'feature']);
  });

  it('pointsText_WhenUnestimated_ShouldBeQuestionMark', () => {
    expect(pointsText(null)).toBe('?');
    expect(pointsText(0)).toBe('0');
    expect(pointsText(5)).toBe('5');
  });
});
