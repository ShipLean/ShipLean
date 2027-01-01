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
    name: `team${n + 1}.example.com`,
    label: `team${n + 1}.example.com`,
  })),
};

export const LONG_NAME = `note.${'reordered_by_dragging_'.repeat(4)}once`;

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

// A host of 118 characters with no hyphen to break at, chosen.
export const LONG_HOST = `${'a'.repeat(106)}.example.com`;

export const longHost: FindingsViewDto = {
  ...findingsSample,
  installationsLabel: LONG_HOST,
  installation: LONG_HOST,
  installations: [{ name: LONG_HOST, label: LONG_HOST }, ...findingsSample.installations],
};

// Call counts in the hundreds of thousands and more.
export const manyCalls: FindingsViewDto = {
  ...findingsSample,
  agents: {
    totalLabel: '1,234,567 tool calls in the same 28 days',
    rows: [
      { name: 'Claude Code', label: '839,505 (68%)', barPercent: 100 },
      { name: 'Cursor', label: '1,234,567 (100%)', barPercent: 50 },
    ],
  },
};
