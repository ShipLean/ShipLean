import { useState } from 'react';
import { ReviewHeader } from '../ReviewHeader';
import { ReviewProvider } from '../reviewState';
import { reviewStates } from './stubReview';

// The header over a read that moves from v3 to v4 while the frame still shows v3 (a newer version waits).
export function ReviewHeaderHarness() {
  const [review, setReview] = useState(reviewStates.ready());
  return (
    <ReviewProvider projectId="p1" itemKey="SHIP-104" review={review} remint={() => undefined}>
      <ReviewHeader />
      <button type="button" data-testid="read-v4" onClick={() => setReview(reviewStates.v4())}>
        v4
      </button>
    </ReviewProvider>
  );
}
