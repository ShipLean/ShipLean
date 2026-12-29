import { Link, useLocation, useNavigate } from 'react-router-dom';
import { Dialog } from '../../../components/Dialog';

// The work item modal as a tour meets it: mounted beside TourHarness, it opens on ?item= in the app's own Dialog.
export function ItemModalStandIn({ openTestId }: { openTestId: string }) {
  const { pathname, search } = useLocation();
  const navigate = useNavigate();
  return (
    <>
      <Link data-testid={openTestId} to={`${pathname}?item=SHIP-1`}>
        Open item
      </Link>
      {new URLSearchParams(search).has('item') ? (
        <Dialog title="SHIP-1" onClose={() => void navigate(pathname)}>
          <p>Item</p>
        </Dialog>
      ) : null}
    </>
  );
}
