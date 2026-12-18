import type {
  DesignCheckDto,
  DesignCheckState,
  DesignRoleDto,
  DesignScaleTokenDto,
  DesignSourceDto,
  DesignSystemDetailDto,
  DesignSystemDto,
  DesignTierDto,
} from '@shiplean/core/api/design';

// A hand-typed answer of GET /api/projects/{id}/design/system for the component tests of both pages and the frame.
// Aurora is DS1 complete, with one failing DS2 check; DS3 and DS4 are not reported.

const check = (
  id: string,
  name: string,
  state: DesignCheckState,
  found: string,
  extra: Partial<DesignCheckDto> = {},
): DesignCheckDto => ({
  id,
  name,
  state,
  found,
  fixPrompt: state === 'fail' ? `Fix check ${id} (${name}).` : null,
  storyKey: null,
  ...extra,
});

const notReported = (id: string, name: string) =>
  check(
    id,
    name,
    'notReported',
    'A person has to judge this. Claim the tier in the manifest once it’s true',
  );

export const auroraTiers: DesignTierDto[] = [
  {
    id: 'DS1',
    name: 'Tokens',
    what: 'One file gives an agent the look',
    passed: 9,
    checks: [
      check('1.1', 'Manifest', 'pass', 'design/design-system.json'),
      check('1.2', 'Front door', 'pass', 'design/README.md'),
      check('1.3', 'Plain CSS', 'pass', 'design/tokens.css'),
      check('1.4', 'Both themes', 'pass', 'Follows the system'),
      check('1.5', 'Roles covered', 'pass', '4 of 4 required roles'),
      check('1.6', 'Scales covered', 'pass', '2 type, 2 space, 2 radius, 1 shadow'),
      check('1.7', 'Values can be read', 'pass', 'Every role resolves in both themes'),
      check('1.8', 'Contrast', 'pass', 'All pairs pass in light and dark'),
      check('1.9', 'Agent pointer', 'pass', 'AGENTS.md points UI work at design/README.md'),
    ],
  },
  {
    id: 'DS2',
    name: 'Reference',
    what: 'An agent can see the product',
    passed: 3,
    checks: [
      check('2.1', 'Logo', 'pass', 'Mark and lockup in light and dark, a mono mark, a favicon'),
      check(
        '2.2',
        'Current screens',
        'fail',
        'The manifest names 1 screenshot folder, and it is missing',
      ),
      check('2.3', 'Both themes', 'pass', 'Every screenshot has a light and a dark picture'),
      check('2.4', 'Main screens covered', 'claimed', 'The repo says these are the main screens'),
    ],
  },
  {
    id: 'DS3',
    name: 'Components',
    what: 'An agent reuses the kit',
    passed: 0,
    checks: [
      notReported('3.1', 'Inventory'),
      notReported('3.2', 'Gallery'),
      notReported('3.3', 'Usage rules'),
      notReported('3.4', 'Tokens only'),
      notReported('3.5', 'Motion and density'),
    ],
  },
  {
    id: 'DS4',
    name: 'Enforced',
    what: 'CI keeps it true',
    passed: 0,
    checks: [
      notReported('4.1', 'Lint bans raw primitives'),
      notReported('4.2', 'No silent opt-outs'),
      notReported('4.3', 'Token sync'),
      notReported('4.4', 'Contrast in CI'),
      notReported('4.5', 'Parity'),
      notReported('4.6', 'Usage lines compile'),
    ],
  },
];

const role = (
  name: string,
  token: string,
  light: string,
  dark: string,
  description: string,
  extra: Partial<DesignRoleDto> = {},
): DesignRoleDto => ({
  role: name,
  description,
  optional: false,
  token,
  light,
  dark,
  isBackground: false,
  onLight: null,
  onDark: null,
  contrastLight: null,
  contrastDark: null,
  needs: null,
  passes: null,
  ...extra,
});

export const auroraRoles: DesignRoleDto[] = [
  role('background', 'ground', '#f6f8fb', '#10141a', 'Page background', { isBackground: true }),
  role('card', 'panel', '#ffffff', '#181d25', 'Panels, cards, tables', { isBackground: true }),
  role('foreground', 'ink', '#1a2230', '#e8edf5', 'Main text', {
    onLight: '#f6f8fb',
    onDark: '#10141a',
    contrastLight: 15.2,
    contrastDark: 14.1,
    needs: 4.5,
    passes: true,
  }),
  role('primary', 'signal', '#2563c9', '#6a9bf0', 'Main action', {
    onLight: '#ffffff',
    onDark: '#10141a',
    contrastLight: 5.4,
    contrastDark: 6.2,
    needs: 3,
    passes: true,
  }),
];

const scale = (token: string, value: string, px: number): DesignScaleTokenDto => ({
  token,
  value,
  px,
});

const aurora: DesignSystemDetailDto = {
  name: 'Aurora',
  look: 'Cool paper and one blue signal colour. Inter, 1 px edges, a soft shadow. Light and dark follow the system.',
  tier: 1,
  tierLabel: 'DS1 Tokens',
  headline: '1 check fails and 1 isn’t reported before it reaches DS2.',
  tiers: auroraTiers,
  roles: auroraRoles,
  scales: {
    type: [scale('--text-small', '13px', 13), scale('--text-body', '15px', 15)],
    space: [scale('--space-s', '8px', 8), scale('--space-m', '12px', 12)],
    radius: [scale('--radius-control', '8px', 8), scale('--radius-card', '12px', 12)],
    shadow: [{ token: '--shadow-card', value: '0 1px 2px rgb(0 0 0 / 12%)', px: null }],
  },
  fontBody: 'Inter',
  fontMono: 'JetBrains Mono',
  logos: [
    {
      key: 'mark',
      path: 'design/logo/mark.svg',
      dataUri:
        'data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCI+PHJlY3Qgd2lkdGg9IjI0IiBoZWlnaHQ9IjI0IiByeD0iNSIgZmlsbD0iIzI1NjNjOSIvPjwvc3ZnPg==',
    },
    { key: 'favicon', path: 'design/logo/favicon.svg', dataUri: null },
  ],
  tokensCss: ':root {\n  --ground: #f6f8fb;\n  --panel: #ffffff;\n}\n',
  agentFiles: [
    { label: 'tokens', path: 'design/tokens.css' },
    { label: 'rules', path: 'design/README.md' },
    { label: 'logo', path: 'design/logo/' },
    { label: 'screens', path: 'design/screens/' },
  ],
  tryPrompt: 'Make a one-page report in the Aurora look. Call design_system for SHIP first.',
};

const source: DesignSourceDto = {
  repo: 'acme/aurora',
  repoUrl: 'https://github.com/acme/aurora',
  branch: 'main',
  manifestPath: 'design/design-system.json',
  manifestUrl: 'https://github.com/acme/aurora/blob/main/design/design-system.json',
  sha: '98eaabd5',
  commitUrl: 'https://github.com/acme/aurora/commit/98eaabd5',
  committedLabel: '12 Dec',
  readLabel: '4 min ago',
};

const unread: DesignSourceDto = {
  ...source,
  sha: null,
  commitUrl: null,
  committedLabel: null,
  readLabel: null,
};

const none = { problem: null, setupPrompt: null, system: null } as const;

/** Ok: Aurora, DS1 passes, check 2.2 fails. */
export const designSystemOk: DesignSystemDto = {
  status: 'ok',
  source,
  problem: null,
  setupPrompt: null,
  system: aurora,
};

/** Stale: the newest manifest has a JSON error; the last good copy is Aurora's. */
export const designSystemStale: DesignSystemDto = {
  status: 'stale',
  source,
  problem: {
    message: 'design/design-system.json on main at c41f07be has a JSON error on line 18.',
    sha: 'c41f07be',
    fileUrl: 'https://github.com/acme/aurora/blob/c41f07be/design/design-system.json',
  },
  setupPrompt: null,
  system: aurora,
};

/** A system that earned nothing: the pill says "Below DS1". */
export const designSystemBelowDs1: DesignSystemDto = {
  ...designSystemOk,
  system: { ...aurora, tier: 0, tierLabel: 'Below DS1' },
};

export const designSystemNoManifest: DesignSystemDto = {
  status: 'noManifest',
  source,
  setupPrompt:
    'Add a design system manifest to this repo. Write design/design-system.json for what is already here.',
  problem: null,
  system: null,
};

export const designSystemBroken: DesignSystemDto = {
  status: 'broken',
  source,
  problem: {
    message: 'design/design-system.json on main at c41f07be has a JSON error on line 18.',
    sha: 'c41f07be',
    fileUrl: 'https://github.com/acme/aurora/blob/c41f07be/design/design-system.json',
  },
  setupPrompt:
    'Fix design/design-system.json in this repo. It has a JSON error on line 18. Change nothing else.',
  system: null,
};

/** Unreadable, with the last good reading kept: the page stays and a note says why. */
export const designSystemUnreadableWithSystem: DesignSystemDto = {
  status: 'unreadable',
  source,
  problem: null,
  setupPrompt: null,
  system: aurora,
};

export const designSystemNoRepository: DesignSystemDto = {
  status: 'noRepository',
  source: null,
  ...none,
};

export const designSystemNotRead: DesignSystemDto = { status: 'notRead', source: unread, ...none };

export const designSystemUnreadable: DesignSystemDto = {
  status: 'unreadable',
  source: unread,
  ...none,
};
