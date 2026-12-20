import { expect, test } from 'vitest';
import { settingsStates } from '../../../../../pages/screenshots/fixtures/demos';
import { DEMO_ASSET_KINDS } from '@shiplean/core/api/demos';
import { adminProject, assets, memberProject, settingsWithAssets } from './assetsData';

test('assets_ShouldHoldEightAssetsOfEveryKindButOtherAndOneVeryLongName', () => {
  const kinds = new Set(assets.assets.map((asset) => asset.kind));

  expect(assets.assets).toHaveLength(8);
  expect(DEMO_ASSET_KINDS.filter((kind) => !kinds.has(kind))).toEqual(['other']);
  expect(Math.max(...assets.assets.map((asset) => asset.name.length))).toBeGreaterThan(80);
});

test('projects_ShouldBeOneAdminAndOneMember', () => {
  expect(adminProject.role).toBe('admin');
  expect(memberProject.role).toBe('member');
  expect(memberProject.id).toBe(adminProject.id);
});

test('withAssets_ShouldBeTheSettingsShotWithTheAssetsFixture', () => {
  expect(settingsStates.withAssets).toEqual(settingsWithAssets);
  expect(settingsStates.off.assets.assets).toEqual([]);
});
