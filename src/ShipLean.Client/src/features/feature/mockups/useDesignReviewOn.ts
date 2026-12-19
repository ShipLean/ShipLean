import { useProjects } from '../../shell/useShellQueries';

/**
 * Whether design review is on for the project (the shell summary's value is already Design AND review). Read from the
 * projects list for the same reason as useDesignOn. Unknown counts as off.
 */
export function useDesignReviewOn(match: { id: string } | { key: string }): boolean {
  const summary = useProjects().data?.find((candidate) =>
    'id' in match ? candidate.id === match.id : candidate.key === match.key,
  );
  return summary?.designReviewEnabled === true;
}
