import { useEffect, useState } from 'react';
import type { RitualSchedule, RitualSchedulePreviewDto } from '@shiplean/core/api/rituals';
import { usePreviewSchedule } from '../ritualQueries';

/** How long the schedule must stay unchanged before the server is asked for its preview. */
export const PREVIEW_DELAY_MS = 300;

interface PreviewState {
  /** The last answer that had no error; it stays while the next one loads. */
  preview: RitualSchedulePreviewDto | null;
  /** The server's reason the schedule is wrong, from the last answer. */
  error: string | null;
  /** The last request failed (no answer at all). */
  failed: boolean;
  loading: boolean;
}

/**
 * The server's preview of a schedule, asked {@link PREVIEW_DELAY_MS} after the last change. An answer for a schedule that has
 * since changed is ignored. Nothing about a cron or a date is worked out here.
 */
export function useSchedulePreview(projectId: string, schedule: RitualSchedule) {
  const { mutateAsync } = usePreviewSchedule(projectId);
  const [state, setState] = useState<PreviewState>({
    preview: null,
    error: null,
    failed: false,
    loading: true,
  });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let current = true;
    const timer = setTimeout(() => {
      setState((last) => ({ ...last, failed: false, loading: true }));
      mutateAsync(schedule).then(
        (answer) => {
          if (!current) return;
          setState({
            preview: answer.error === null ? answer : null,
            error: answer.error,
            failed: false,
            loading: false,
          });
        },
        () => {
          if (current) setState((last) => ({ ...last, failed: true, loading: false }));
        },
      );
    }, PREVIEW_DELAY_MS);
    return () => {
      current = false;
      clearTimeout(timer);
    };
  }, [mutateAsync, schedule, attempt]);

  return { ...state, retry: () => setAttempt((count) => count + 1) };
}
