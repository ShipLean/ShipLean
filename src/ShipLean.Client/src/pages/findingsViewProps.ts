import type { ProjectDto } from '@shiplean/core/api/projects';
import type { FindingsViewProps } from '../features/findings/FindingsView';
import type { SetSearchParams } from './settingsDialogProps';

// What the Findings page gives its view: the installation the address names, and the way to change it there.
export function findingsViewProps(
  project: ProjectDto,
  params: URLSearchParams,
  setParams: SetSearchParams,
): FindingsViewProps {
  return {
    project,
    installation: params.get('installation') || null,
    onInstallation: (installation) => {
      const next = new URLSearchParams(params);
      if (installation === null) next.delete('installation');
      else next.set('installation', installation);
      setParams(next, { replace: true });
    },
  };
}
