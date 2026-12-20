import type { DemoAssetsDto } from '@shiplean/core/api/demos';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { demosTestIds as ids } from '../../../demos/testIds';
import { Panel } from '../../draft/Panel';

export interface AssetsPanelProps {
  project: ProjectDto;
  assets: DemoAssetsDto;
  readOnly: boolean;
}

// TODO: list the assets by kind with their previews, and give an admin the Add asset button and a row's Edit.
/** A project's music, voices, logos, images, fonts and clips for its videos. */
export function AssetsPanel({ assets }: AssetsPanelProps) {
  return (
    <Panel title="Assets" testId={ids.demoAssetsPanel} count={assets.assets.length}>
      {null}
    </Panel>
  );
}
