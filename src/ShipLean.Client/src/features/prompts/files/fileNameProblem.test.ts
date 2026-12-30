import { describe, expect, it } from 'vitest';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/prompts/prompt-file-names.json';
import { fileNameProblem } from './fileNameProblem';

describe('fileNameProblem', () => {
  it.each(fixture.valid)('fileNameProblem_WhenTheNameIsValid_ShouldAllowIt: %j', (name) => {
    expect(fileNameProblem(name, [], 80)).toBeNull();
  });

  it.each(fixture.invalid)(
    'fileNameProblem_WhenTheNameIsInvalid_ShouldRefuseIt: $why',
    ({ name }) => {
      expect(fileNameProblem(name, [], 80)).not.toBeNull();
    },
  );

  it('fileNameProblem_WhenAnEarlierNameMatchesIgnoringCase_ShouldNameIt', () => {
    expect(fileNameProblem('Stage.py', ['notes.md', 'stage.py'], 80)).toBe(
      'There is already a file called stage.py.',
    );
  });
});
