import { useQueryClient } from '@tanstack/react-query';
import { useLocation } from 'react-router-dom';
import { ToastHost } from '../../../../components/ToastHost';
import { adminProject } from '../../parts/ct/projectFixture';
import { useRituals } from '../../ritualQueries';
import { RitualsList } from '../RitualsList';
import { listHarnessIds } from './harnessIds';

// The list as the page places it (inside the page's gutter, which the list cancels), the address a click led to, the state of
// the list's own read and a button that reads it again, the way a teammate's change does (ritualChanged).
export function RitualsListHarness() {
  const location = useLocation();
  const client = useQueryClient();
  const list = useRituals(adminProject.id);
  return (
    <>
      <div className="p-4">
        <div className="-m-4">
          <RitualsList project={adminProject} />
        </div>
      </div>
      <output
        data-testid={listHarnessIds.location}
      >{`${location.pathname}${location.search}`}</output>
      <output data-testid={listHarnessIds.status}>{`${list.status}/${list.fetchStatus}`}</output>
      <button
        type="button"
        data-testid={listHarnessIds.refetch}
        className="fixed right-0 bottom-0 z-10"
        // Pressing it must not take the focus: a teammate's change doesn't.
        onMouseDown={(event) => event.preventDefault()}
        onClick={() => void client.invalidateQueries()}
      >
        refetch
      </button>
      <ToastHost />
    </>
  );
}
