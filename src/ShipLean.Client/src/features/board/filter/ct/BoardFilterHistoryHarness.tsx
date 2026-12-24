import { useLocation, useNavigate } from 'react-router-dom';
import { BoardHarness } from '../../ct/BoardHarness';
import { LocationProbe } from '../../ct/LocationProbe';
import { filterHistoryIds } from './filterHistoryIds';

// The board with the router's history in reach (CT only): a push that carries an open item's history state, a push
// to another page, the browser's Back, and the state on the current entry.
export function BoardFilterHistoryHarness() {
  const navigate = useNavigate();
  const { state, pathname } = useLocation();
  return (
    <>
      <button
        type="button"
        data-testid={filterHistoryIds.openItem}
        onClick={() =>
          void navigate('/p/SHIP/boards/stories?item=SHIP-1', {
            state: { itemPeek: true, itemPeekDepth: 1, itemPeekLanded: false },
          })
        }
      >
        open item
      </button>
      <button
        type="button"
        data-testid={filterHistoryIds.elsewhere}
        onClick={() => void navigate('/elsewhere')}
      >
        elsewhere
      </button>
      <button type="button" data-testid={filterHistoryIds.back} onClick={() => void navigate(-1)}>
        back
      </button>
      <output data-testid={filterHistoryIds.state}>{JSON.stringify(state)}</output>
      <LocationProbe />
      {/* The board is drawn only under /p/, so another page unmounts it and Back mounts a fresh one. */}
      {pathname.startsWith('/p/') ? <BoardHarness /> : null}
    </>
  );
}
