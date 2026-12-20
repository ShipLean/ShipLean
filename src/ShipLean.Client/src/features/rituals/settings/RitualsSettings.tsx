import type { ProjectDto, ProjectGeneralSettings } from '@shiplean/core/api/projects';
import type { TabProps } from '../../settings/draft/tabProps';
import { ritualsTestIds } from '../testIds';

// TODO: the Rituals panel of Project settings (design/screens/ritual-settings.light.png): the switch, disabled with a link to
// General while the project has no agent connection. `saved` is the settings as the server last sent them.
export function RitualsSettings({
  project,
  saved,
  draft,
  readOnly,
}: TabProps & { project: ProjectDto; saved: ProjectGeneralSettings }) {
  return (
    <div
      data-testid={ritualsTestIds.settingsPanel}
      data-project-id={project.id}
      data-saved-enabled={String(saved.ritualsEnabled)}
      data-draft-enabled={String(draft.ritualsEnabled)}
      data-read-only={String(readOnly)}
    />
  );
}
