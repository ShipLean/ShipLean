import type { FindingsViewDto } from '@shiplean/core/api/findings';
import { findingsSample } from '../../../features/findings/ct/stubFindings';
import { SHELL_PROJECT, stubShell } from '../shellStub';
import type { Page } from '../shoot';

export const FINDINGS_ROUTE = '/p/SHIP/findings';

// The shell with Findings in the side menu.
export async function stubFindingsShell(page: Page) {
  const { id, key, name, role, memberCount } = SHELL_PROJECT;
  await stubShell(page, {
    projects: [
      {
        id,
        key,
        name,
        role,
        memberCount,
        isOnlyAdmin: false,
        meetingsEnabled: false,
        sprintsEnabled: true,
        designEnabled: false,
        designReviewEnabled: false,
        ritualsEnabled: false,
        findingsEnabled: true,
      },
    ],
  });
}

export const emptyFindings: FindingsViewDto = {
  ...findingsSample,
  installationsLabel: 'no installations',
  activePeopleLabel: null,
  empty: true,
  installations: [],
  names: [],
  agents: null,
};

export const sevenInstallations: FindingsViewDto = {
  ...findingsSample,
  installationsLabel: 'all 7 installations',
  installations: Array.from({ length: 7 }, (_, n) => ({
    name: `decks${n + 1}.example.com`,
    label: `decks${n + 1}.example.com`,
  })),
};

export const LONG_NAME = `slides.${'reordered_by_dragging_'.repeat(4)}once`;

// A name that is new and carries no person, and one long enough to need wrapping.
export const edgeNames: FindingsViewDto = {
  ...findingsSample,
  activePeopleLabel: null,
  names: [
    {
      name: LONG_NAME,
      source: 'web',
      sourceLabel: 'Web',
      peopleLabel: '–',
      peopleLongLabel: null,
      usesLabel: '1,204',
      usesBeforeLabel: '0',
      changeLabel: 'New',
    },
    findingsSample.names[0],
  ],
  namesNote: '200 of 340 names',
};
