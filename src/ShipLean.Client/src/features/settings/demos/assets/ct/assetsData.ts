import demoAssets from '../../../../../../../ShipLean.TestSupport/DtoFixtures/demos/demo-assets.json' with { type: 'json' };
import type { DemoAssetsDto, ProjectDemoSettingsDto } from '@shiplean/core/api/demos';
import settingsDefault from '../../../../../../../ShipLean.TestSupport/DtoFixtures/demos/project-demo-settings.json' with { type: 'json' };
import { projectDto } from '../../../draft/ct/projectDto';

/** The eight assets of demo-assets.json (every kind but Other, one with a very long name). */
export const assets = demoAssets as DemoAssetsDto;

/** The pinned Demos settings with those assets in them: what the specs stub `GET demo-settings` with. */
export const settingsWithAssets: ProjectDemoSettingsDto = {
  ...(settingsDefault as ProjectDemoSettingsDto),
  assets,
};

/** The pinned Demos settings with no assets. */
export const settingsWithoutAssets = settingsDefault as ProjectDemoSettingsDto;

export const adminProject = projectDto('admin');
export const memberProject = projectDto('member');
