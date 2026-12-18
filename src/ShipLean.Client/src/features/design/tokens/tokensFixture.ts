import type { DesignRoleDto, DesignSystemDto } from '@shiplean/core/api/design';
import { designSystemOk } from '../ct/designSystemFixture';

const svg = (fill: string) =>
  `data:image/svg+xml;base64,${btoa(`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 24"><rect width="120" height="24" rx="5" fill="${fill}"/></svg>`)}`;

const base = designSystemOk.system!;
const roles: DesignRoleDto[] = [
  ...base.roles,
  {
    role: 'destructive',
    description: 'Delete, error',
    optional: false,
    token: 'danger',
    light: '#e8a0a0',
    dark: '#a02020',
    isBackground: false,
    onLight: '#ffffff',
    onDark: '#10141a',
    contrastLight: 2.1,
    contrastDark: 1.8,
    needs: 4.5,
    passes: false,
  },
  {
    role: 'ring',
    description: 'Focus ring',
    optional: false,
    token: 'ring',
    light: null,
    dark: 'oklch(62% 0.2 250 / 0.5)',
    isBackground: false,
    onLight: '#ffffff',
    onDark: '#10141a',
    contrastLight: null,
    contrastDark: null,
    needs: null,
    passes: null,
  },
  {
    role: 'accent',
    description: 'Hover or selected background',
    optional: true,
    token: 'tint',
    light: '#dbe7fb',
    dark: '#1f2d47',
    isBackground: true,
    onLight: null,
    onDark: null,
    contrastLight: null,
    contrastDark: null,
    needs: null,
    passes: null,
  },
];

/** Aurora with a failing contrast, a missing and a non-hex value, an optional role, six logos (mono missing), type given out of order, no shadow. */
export const tokensSystem: DesignSystemDto = {
  ...designSystemOk,
  system: {
    ...base,
    roles,
    logos: [
      { key: 'lockup-light', path: 'design/logo/lockup-light.svg', dataUri: svg('#2563c9') },
      { key: 'lockup-dark', path: 'design/logo/lockup-dark.svg', dataUri: svg('#6a9bf0') },
      { key: 'mark', path: 'design/logo/mark.svg', dataUri: svg('#2563c9') },
      { key: 'mark-dark', path: 'design/logo/mark-dark.svg', dataUri: svg('#6a9bf0') },
      { key: 'mono', path: 'design/logo/mono.svg', dataUri: null },
      { key: 'favicon', path: 'design/logo/favicon.svg', dataUri: svg('#2563c9') },
    ],
    scales: {
      type: [
        { token: '--text-small', value: '13px', px: 13 },
        { token: '--text-display', value: '90px', px: 90 },
        { token: '--text-body', value: '15px', px: 15 },
      ],
      space: [
        { token: '--space-s', value: '8px', px: 8 },
        { token: '--space-huge', value: '120px', px: 120 },
      ],
      radius: [{ token: '--radius-card', value: '12px', px: 12 }],
      shadow: [],
    },
  },
};
