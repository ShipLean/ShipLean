import type { FeatureBoardViewDto } from '@shiplean/core/api/views';
import { tokenPeople, tokenRow, tokenTotal } from '../../taskboard/ct/tokenFixtures';
import { PARENT_VIEW } from './fixtures';

/** The Feature board of a token project. Every number is the server's: none adds up from the rows. */
export const TOKEN_PARENT_VIEW: FeatureBoardViewDto = {
  ...PARENT_VIEW,
  header: {
    ...PARENT_VIEW.header,
    pointsClosed: null,
    pointsTotal: null,
    tasksClosed: 2,
    tasksTotal: 5,
    tokens: tokenTotal(590_000, 270_000, 1),
  },
  sections: PARENT_VIEW.sections.map((section, index) => ({
    ...section,
    pointsClosed: null,
    pointsTotal: null,
    tokens: tokenTotal([185_000, 405_000, 0][index], [0, 270_000, 0][index], index === 1 ? 1 : 0),
  })),
  rows: PARENT_VIEW.rows.map(tokenRow),
  peopleRows: tokenPeople(PARENT_VIEW.peopleRows),
};
