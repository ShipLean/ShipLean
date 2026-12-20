import { useLocation } from 'react-router-dom';
import { RitualsBlocked } from '../../list/RitualsBlocked';
import { RitualsEmpty } from '../../list/RitualsEmpty';
import { harnessIds } from './harnessIds';
import { adminProject } from './projectFixture';

// The empty and the blocked part as RitualsList places them: with no margin of their own, and the address they led to.
export function RitualsStatesHarness({
  which,
  canManage,
}: {
  which: 'empty' | 'blocked';
  canManage: boolean;
}) {
  const location = useLocation();
  return (
    <>
      {which === 'empty' ? (
        <RitualsEmpty project={adminProject} canManage={canManage} />
      ) : (
        <RitualsBlocked project={adminProject} canManage={canManage} />
      )}
      <output data-testid={harnessIds.location}>{`${location.pathname}${location.search}`}</output>
    </>
  );
}
