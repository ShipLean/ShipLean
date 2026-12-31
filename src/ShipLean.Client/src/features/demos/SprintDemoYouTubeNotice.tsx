import { showToast } from '../../components/toastStore';
import { useRetryYouTube } from './demosApi';
import type { DemoProps } from './DemoProps';
import { DemoYouTubeNotice } from './DemoYouTubeNotice';

/** The sprint's YouTube notice, with its Retry. */
export function SprintDemoYouTubeNotice({ demo }: DemoProps) {
  const retry = useRetryYouTube(demo.sprintId);
  return (
    <DemoYouTubeNotice
      youTube={demo.youTube}
      canRetry={demo.actions.canRetryYouTube}
      retrying={retry.isPending}
      onRetry={() =>
        retry.mutate(undefined, {
          onError: (failure) => showToast(failure.message, { tone: 'danger' }),
        })
      }
    />
  );
}
