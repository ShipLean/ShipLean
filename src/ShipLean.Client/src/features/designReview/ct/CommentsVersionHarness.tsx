import { CommentsTab } from '../comments/CommentsTab';
import { ReviewProvider, useReview } from '../reviewState';
import { reviewStates } from './stubReview';

function Swap() {
  const { setShownDesign } = useReview();
  return (
    <button
      type="button"
      data-testid="show-v4"
      onClick={() => setShownDesign(reviewStates.v4().design)}
    >
      v4
    </button>
  );
}

// The Comments tab over a read that is at v4 (two comments resolved in v4) while the frame still shows v3, then swaps to v4.
export function CommentsVersionHarness() {
  const review = { ...reviewStates.v4(), design: reviewStates.ready().design };
  return (
    <ReviewProvider projectId="p1" itemKey="SHIP-104" review={review} remint={() => undefined}>
      <CommentsTab />
      <Swap />
    </ReviewProvider>
  );
}
