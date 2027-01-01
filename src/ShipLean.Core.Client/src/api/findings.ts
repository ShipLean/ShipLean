// Findings (SHIP-3260 K6): what people and agents use in a project's apps, one read per page. The labels come from the server.
import { api } from './client';

export interface FindingsInstallationDto {
  name: string;
  label: string;
}

export interface FindingsNameRowDto {
  name: string;
  source: 'web' | 'mcp';
  sourceLabel: string;
  peopleLabel: string;
  /** The phone's form; null where no use carries a person. */
  peopleLongLabel: string | null;
  usesLabel: string;
  usesBeforeLabel: string;
  changeLabel: string;
}

export interface FindingsAgentRowDto {
  name: string;
  label: string;
  barPercent: number;
}

export interface FindingsAgentsDto {
  totalLabel: string;
  rows: FindingsAgentRowDto[];
}

export interface FindingsViewDto {
  appName: string;
  periodLabel: string;
  installationsLabel: string;
  activePeopleLabel: string | null;
  /** The chosen installation; null for all of them. */
  installation: string | null;
  /** True when nothing has ever arrived. */
  empty: boolean;
  installations: FindingsInstallationDto[];
  names: FindingsNameRowDto[];
  namesNote: string | null;
  agents: FindingsAgentsDto | null;
}

export const findingsKeys = {
  view: (projectId: string, installation: string | null) =>
    ['projects', projectId, 'findings', installation] as const,
};

export const getFindings = (projectId: string, installation: string | null = null) => {
  const search = installation === null ? '' : `?${new URLSearchParams({ installation })}`;
  return api.get<FindingsViewDto>(
    `/api/projects/${encodeURIComponent(projectId)}/findings${search}`,
  );
};
