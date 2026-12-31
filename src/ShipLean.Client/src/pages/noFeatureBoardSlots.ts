import type { ProjectDto } from '@shiplean/core/api/projects';
import type { NoFeatureBoardSettingsSlotProps } from '../slots/NoFeatureBoardSettingsSlot';
import type { NoFeatureBoardSlotProps } from '../slots/NoFeatureBoardSlot';
import { settingsDialogProps, type SetSearchParams } from './settingsDialogProps';

// The board of the work with no Feature; its settings dialog is the Taskboard's, its section the query's ?settings=.
export function noFeatureBoardSlots(
  project: ProjectDto,
  params: URLSearchParams,
  setParams: SetSearchParams,
): {
  noFeatureBoard: NoFeatureBoardSlotProps;
  noFeatureBoardSettings: NoFeatureBoardSettingsSlotProps;
} {
  return {
    noFeatureBoard: { project },
    noFeatureBoardSettings: { project, ...settingsDialogProps(params, setParams) },
  };
}
