import { expect, test } from 'vitest';
import { LONG_PROMPT_LINE, LONG_RITUAL_NAME, listWithLongName, longRitual } from './fixtures';

test('fixtures_ShouldHoldTheLongNameAndTheLongPromptLine', () => {
  expect(LONG_RITUAL_NAME.length).toBeGreaterThan(80);
  expect(LONG_PROMPT_LINE).toHaveLength(400);
  expect(LONG_PROMPT_LINE).not.toContain('\n');
  expect(longRitual.prompt.split('\n')[0]).toHaveLength(400);
  expect(listWithLongName.rituals.map((r) => r.name)).toContain(LONG_RITUAL_NAME);
});
