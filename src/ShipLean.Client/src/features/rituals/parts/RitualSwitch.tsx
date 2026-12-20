import { ritualsTestIds } from '../testIds';

export interface RitualSwitchProps {
  project: { id: string };
  ritualId: string;
  name: string;
  enabled: boolean;
  canManage: boolean;
}

// TODO: the on/off switch of a ritual, read-only for a member; it writes through useSetRitualEnabled.
export function RitualSwitch({ project, ritualId, name, enabled, canManage }: RitualSwitchProps) {
  return (
    <span
      data-testid={ritualsTestIds.ritualSwitch}
      data-project-id={project.id}
      data-ritual-id={ritualId}
      data-name={name}
      data-enabled={String(enabled)}
      data-can-manage={String(canManage)}
    />
  );
}
