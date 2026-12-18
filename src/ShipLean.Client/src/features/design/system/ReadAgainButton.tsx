import { useReadDesignSystem } from '../designQueries';
import { showToast } from '../../../components/toastStore';
import { designTestIds } from '../testIds';

// Reads the repository now. While it runs the button is disabled and says "Reading…"; the answer replaces the page's data.
export function ReadAgainButton({
  projectId,
  label = 'Read again',
  testId = designTestIds.readAgain,
}: {
  projectId: string;
  label?: string;
  testId?: string;
}) {
  const read = useReadDesignSystem(projectId);
  return (
    <button
      type="button"
      className="btn"
      data-testid={testId}
      disabled={read.isPending}
      onClick={() =>
        read.mutate(undefined, {
          onError: () => showToast('Could not read the repository', { tone: 'danger' }),
        })
      }
    >
      {read.isPending ? 'Reading…' : label}
    </button>
  );
}
