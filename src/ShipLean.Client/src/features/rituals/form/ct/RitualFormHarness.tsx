import { Link, useLocation } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { ToastHost } from '../../../../components/ToastHost';
import { UnsavedGuardHost } from '../../../workItem/form/UnsavedGuardHost';
import type { RitualStarterId } from '../../ritualQueries';
import { RitualForm } from '../RitualForm';
import { harnessIds } from './harnessIds';

const project: ProjectDto = {
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  description: '',
  role: 'admin',
  memberCount: 5,
  workingDays: [1, 2, 3, 4, 5],
  velocityWindow: 3,
  velocityOverride: null,
  nextItemNumber: 184,
};

// The form as the page mounts it (edge to edge under the top bar), with the unsaved-changes guard, the toasts, a link out of
// the page and the address the form went to.
export function RitualFormHarness({
  ritualId,
  starter,
}: {
  ritualId?: string;
  starter?: RitualStarterId;
}) {
  const location = useLocation();
  return (
    <>
      <UnsavedGuardHost />
      <div className="p-4">
        <div className="-m-4">
          <RitualForm project={project} ritualId={ritualId} starter={starter} />
        </div>
      </div>
      <Link data-testid={harnessIds.leave} to="/elsewhere">
        leave
      </Link>
      <output data-testid={harnessIds.location}>{location.pathname}</output>
      <ToastHost />
    </>
  );
}
