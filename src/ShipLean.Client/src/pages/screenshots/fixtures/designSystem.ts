import type {
  DesignLogoDto,
  DesignRoleDto,
  DesignScaleTokenDto,
  DesignSystemDto,
} from '@shiplean/core/api/design';
import { designSystemOk, designSystemStale } from '../../../features/design/ct/designSystemFixture';

// Design › Tokens for the page shots (design/screens/design-tokens): Aurora with every role, six logos, six type sizes, six
// spaces, three radii and no shadow, the way the mock-up draws a finished system. Logos are drawn as plain SVG shapes.

const svg = (fill: string, width: number) =>
  `data:image/svg+xml;base64,${btoa(`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${width} 24"><rect width="${width}" height="24" rx="5" fill="${fill}"/></svg>`)}`;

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
  onLight: '#ffffff',
  onDark: '#10141a',
  contrastLight: null,
  contrastDark: null,
  needs: null,
  passes: null,
  ...extra,
});

const checked = (light: number, dark: number, needs = 4.5): Partial<DesignRoleDto> => ({
  contrastLight: light,
  contrastDark: dark,
  needs,
  passes: true,
});

const roles: DesignRoleDto[] = [
  role('background', '--color-ground', '#f6f8fb', '#10141a', 'Page background', {
    isBackground: true,
    onLight: null,
    onDark: null,
  }),
  role('card', '--color-panel', '#ffffff', '#181d25', 'Panels, cards, tables', {
    isBackground: true,
    onLight: null,
    onDark: null,
  }),
  role('foreground', '--color-ink', '#1a2230', '#e8edf5', 'Main text', checked(15.2, 14.1)),
  role(
    'muted-foreground',
    '--color-ink-muted',
    '#5b6678',
    '#9aa6b8',
    'Secondary text',
    checked(5.6, 6.9),
  ),
  role('border', '--color-edge', '#dde3ec', '#2a3340', 'Dividers and edges', {
    isBackground: true,
    onLight: null,
    onDark: null,
  }),
  role('primary', '--color-signal', '#2563c9', '#6a9bf0', 'Main action', checked(5.4, 6.2, 3)),
  role('primary-foreground', '--color-signal-ink', '#ffffff', '#10141a', 'Text on primary', {
    ...checked(5.4, 6.2),
    onLight: '#2563c9',
    onDark: '#6a9bf0',
  }),
  role('destructive', '--color-danger', '#b3261e', '#ff8a80', 'Delete, error', checked(6.4, 7.1)),
  role('success', '--color-ok', '#1b7a4b', '#4cc38a', 'Done, healthy', checked(5.3, 7.8)),
  role('warning', '--color-wait', '#8a6100', '#e0b24f', 'Needs attention', checked(5.2, 8.8)),
  role('ring', '--color-signal', '#2563c9', '#6a9bf0', 'Focus ring', checked(5.4, 6.2, 3)),
  role('accent', '--color-tint', '#dbe7fb', '#1f2d47', 'Hover or selected background', {
    optional: true,
    isBackground: true,
    onLight: null,
    onDark: null,
  }),
  role('accent-foreground', '--color-ink', '#1a2230', '#e8edf5', 'Text on accent', {
    optional: true,
    onLight: '#dbe7fb',
    onDark: '#1f2d47',
    ...checked(12.9, 11.5),
  }),
];

const scale = (token: string, px: number): DesignScaleTokenDto => ({
  token,
  value: `${px}px`,
  px,
});

const logo = (key: string, fill: string, width: number): DesignLogoDto => ({
  key,
  path: `design/logo/${key}.svg`,
  dataUri: svg(fill, width),
});

const logos = [
  logo('lockup-light', '#2563c9', 120),
  logo('lockup-dark', '#6a9bf0', 120),
  logo('mark', '#2563c9', 24),
  logo('mark-dark', '#6a9bf0', 24),
  logo('mono', '#1a2230', 24),
  logo('favicon', '#2563c9', 24),
];

const scales = {
  type: [
    scale('--text-screen', 22),
    scale('--text-title', 18),
    scale('--text-body', 15),
    scale('--text-small', 13),
    scale('--text-meta', 12),
    scale('--text-caption', 11),
  ],
  space: [
    scale('--space-xs', 4),
    scale('--space-s', 8),
    scale('--space-m', 12),
    scale('--space-l', 16),
    scale('--space-xl', 24),
    scale('--space-xxl', 32),
  ],
  radius: [scale('--radius-control', 10), scale('--radius-card', 12), scale('--radius-sheet', 20)],
  shadow: [],
};

// What Overview and Tokens draw: the roles, logos and scales of one finished Aurora. Tier, checks and headline stay the small fixture's.
const finished = (dto: DesignSystemDto): DesignSystemDto => ({
  ...dto,
  system: { ...dto.system!, roles, logos, scales },
});

export const okShotSystem = finished(designSystemOk);
export const staleShotSystem = finished(designSystemStale);
export const tokensShotSystem = finished(designSystemOk);
