import { ApiRequestError } from '@shiplean/core/api/client';
import { useQueryClient } from '@tanstack/react-query';
import { useEffect } from 'react';
import { useSearchParams } from 'react-router-dom';
import { projectsKey } from '../../queries/shared';
import { isDesignDisabled } from '../design/designErrors';
import { DesignOff } from '../design/DesignOff';
import { useDesignFrame, useDesignReview } from './designReviewQueries';
import { ReviewFrame } from './ReviewFrame';
import { ReviewPanel } from './ReviewPanel';
import { ReviewProvider } from './reviewState';
import { ReviewSheets } from './ReviewSheets';
import { designReviewTestIds as ids } from './testIds';
import { useDesignReviewEvents } from './useDesignReviewEvents';
import { useTouchLayout } from './useTouchLayout';
import { VersionGate } from './version/VersionGate';

// The API refuses a read of a project with design review off with this code (C#: ApiException.DesignReviewDisabled).
const isReviewDisabled = (error: unknown): boolean =>
  error instanceof ApiRequestError && error.code === 'design_review_disabled';

// A design opened for review: the design in its frame on the left, the panel on the right (sheets on a phone). Shown by the
// mock-up viewer in place of the plain frame when the file is a design and the project has design review on. `toggleSlot` is
// the viewer's header row, where a phone's click-to-comment toggle goes.
export function DesignReviewPage({
  projectId,
  itemKey,
  name,
  toggleSlot = null,
}: {
  projectId: string;
  itemKey: string;
  name: string;
  toggleSlot?: HTMLElement | null;
}) {
  const review = useDesignReview(projectId, itemKey, name);
  const frame = useDesignFrame(projectId, itemKey, name);
  const touch = useTouchLayout();
  // An Inbox link opens the page with ?comment=<id>: that comment starts selected.
  const [search] = useSearchParams();
  useDesignReviewEvents(projectId, itemKey, name, review.data?.feature.id);
  // Review turned off while the page was open: refresh the projects list, so the viewer drops to the plain frame (what a fresh load shows).
  const queryClient = useQueryClient();
  const reviewDisabled = isReviewDisabled(review.error);
  useEffect(() => {
    if (reviewDisabled) void queryClient.invalidateQueries({ queryKey: projectsKey });
  }, [reviewDisabled, queryClient]);

  if (reviewDisabled) return null;
  if (isDesignDisabled(review.error)) return <DesignOff />;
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
      <VersionGate>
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
          {touch ? <ReviewSheets toggleSlot={toggleSlot} /> : <ReviewPanel />}
        </div>
      </VersionGate>
    </ReviewProvider>
  );
}
