import { useQueryClient } from '@tanstack/react-query';
import { ToastHost } from '../../../../components/ToastHost';
import { useRituals } from '../../ritualQueries';
import { RitualsHeader } from '../RitualsHeader';
import { RitualSwitch } from '../RitualSwitch';
import { harnessIds } from './harnessIds';
import { adminProject } from './projectFixture';
import { useState } from 'react';

// The switch as the screens use it: in a row of the list (a click on the row opens it) and in the page's bar, fed from the
// list read the way the screens feed it. `refetch` stands for a teammate's change arriving.
export function RitualSwitchHarness({
  variant,
  canManage,
  ritualId,
}: {
  variant: 'row' | 'bar';
  canManage: boolean;
  ritualId: string;
}) {
  const { data } = useRituals(adminProject.id);
  const client = useQueryClient();
  const [opened, setOpened] = useState(0);
  const ritual = data?.rituals.find((item) => item.id === ritualId);
  if (ritual === undefined) return null;
  const control = (
    <RitualSwitch
      project={adminProject}
      ritualId={ritual.id}
      name={ritual.name}
      enabled={ritual.enabled}
      canManage={canManage}
    />
  );
  return (
    <>
      {variant === 'row' ? (
        <div
          data-testid={harnessIds.row}
          className="flex items-center justify-between gap-3 p-4"
          onClick={() => setOpened((count) => count + 1)}
        >
          <span>{ritual.name}</span>
          {control}
        </div>
      ) : (
        <RitualsHeader title={ritual.name} beside={control} />
      )}
      <output data-testid={harnessIds.rowOpened}>{opened}</output>
      <button
        type="button"
        data-testid={harnessIds.refetch}
        onClick={() => void client.invalidateQueries()}
      >
        refetch
      </button>
      <ToastHost />
    </>
  );
}
