import { useEffect, useRef } from 'react';
import { usePending } from '../actions/ActionRunnerProvider';
import { useInvalidateRetro } from './queries';

// A point sent, or settled by a retry: read the retro again.
export function useReadRetroWhenSent(projectId: string): void {
  const invalidate = useInvalidateRetro();
  const pending = usePending((p) => p.action.area === 'retro');
  const sentIds = useRef<Set<string> | null>(null);
  useEffect(() => {
    const sent = pending.filter((p) => p.state === 'sent').map((p) => p.id);
    if (sentIds.current === null) {
      sentIds.current = new Set(sent);
      return;
    }
    const seen = sentIds.current;
    const fresh = sent.filter((id) => !seen.has(id));
    for (const id of fresh) seen.add(id);
    if (fresh.length > 0) void invalidate(projectId);
  }, [pending, invalidate, projectId]);
}
