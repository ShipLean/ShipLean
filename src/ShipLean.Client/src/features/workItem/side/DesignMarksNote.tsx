import { DesignMarkIcon } from '../../designReview/DesignMarkIcon';
import { featureTestIds as ids } from '../../feature/testIds';

// The note under a Feature's list that explains the two marks. Other work items never show it.
export function DesignMarksNote({ reviewOn }: { reviewOn: boolean }) {
  return (
    <p data-testid={ids.railMockupHint} className="m-0 text-[length:var(--text-sm)] text-ink-muted">
      ▣ marks a picture or page as a screen mock-up. Press it to switch the mark on or off.
      {reviewOn ? (
        <>
          {' '}
          <DesignMarkIcon /> does the same for a design to review, on HTML pages. A page can use any
          file on this Feature by name.
        </>
      ) : (
        ' A page can use any file on this Feature by name.'
      )}
    </p>
  );
}
