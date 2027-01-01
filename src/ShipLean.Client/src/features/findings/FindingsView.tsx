import type { ProjectDto } from '@shiplean/core/api/projects';

export interface FindingsViewProps {
  project: ProjectDto;
  /** The one installation shown; null for all of them. */
  installation: string | null;
  onInstallation(installation: string | null): void;
}

// TODO: an empty slot until the Findings view replaces it: the query, its loading and error states, and what it shows.
// eslint-disable-next-line @typescript-eslint/no-unused-vars
export function FindingsView(_props: FindingsViewProps) {
  return null;
}
