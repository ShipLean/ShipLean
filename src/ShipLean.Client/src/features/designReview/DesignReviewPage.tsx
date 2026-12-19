import { useSearchParams } from 'react-router-dom';
import { useDesignFrame, useDesignReview } from './designReviewQueries';
import { ReviewFrame } from './ReviewFrame';
import { ReviewPanel } from './ReviewPanel';
import { ReviewProvider } from './reviewState';
import { ReviewSheets } from './ReviewSheets';
import { designReviewTestIds as ids } from './testIds';
import { useDesignReviewEvents } from './useDesignReviewEvents';
import { useTouchLayout } from './useTouchLayout';

// A design opened for review: the design in its frame on the left, the panel on the right (sheets on a phone). Shown by the
// mock-up viewer in place of the plain frame when the file is a design and the project has design review on.
export function DesignReviewPage({
  projectId,
  itemKey,
  name,
}: {
  projectId: string;
  itemKey: string;
  name: string;
}) {
  const review = useDesignReview(projectId, itemKey, name);
  const frame = useDesignFrame(projectId, itemKey, name);
  const touch = useTouchLayout();
  // An Inbox link opens the page with ?comment=<id>: that comment starts selected.
  const [search] = useSearchParams();
  useDesignReviewEvents(projectId, itemKey, name, review.data?.feature.id);

  if (review.isError) {
    return (
      <div className="flex items-center gap-3 p-4">
        <p data-testid={ids.loadError} className="m-0 text-sm">
          This review can&apos;t be shown right now.
        </p>
        <button
          type="button"
          className="btn"
          data-testid={ids.loadRetry}
          onClick={() => void review.refetch()}
        >
          Retry
        </button>
      </div>
    );
  }
  if (review.data === undefined) return null;

  return (
    <ReviewProvider
      projectId={projectId}
      itemKey={itemKey}
      review={review.data}
      initialSelectedId={search.get('comment')}
      remint={frame.remint}
    >
      <div
        data-testid={ids.page}
        className="relative grid min-h-0 flex-1 grid-cols-[minmax(0,1fr)_372px] grid-rows-[minmax(0,1fr)] touch:flex touch:flex-col"
      >
        <div className="grid min-h-0 flex-1 bg-sunken p-3 touch:p-0">
          {frame.data ? (
            <ReviewFrame baseUrl={frame.data.baseUrl} name={name} />
          ) : frame.isError ? (
            <div className="flex items-center gap-3 p-4">
              <p data-testid={ids.frameError} className="m-0 text-sm">
                This page can&apos;t be shown right now.
              </p>
              <button
                type="button"
                className="btn"
                data-testid={ids.frameRetry}
                onClick={() => void frame.refetch()}
              >
                Retry
              </button>
            </div>
          ) : null}
        </div>
        {touch && <ReviewSheets />}
        {!touch && <ReviewPanel />}
      </div>
    </ReviewProvider>
  );
}
