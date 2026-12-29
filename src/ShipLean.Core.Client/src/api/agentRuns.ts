// Every agent run on the install, for the instance admin's Agents tab. C#: ShipLean.Contracts.Agents.AgentRun*. Labels are built on
// the server in the viewer's zone.
import type { AgentSessionDto, AgentSessionState } from './agentSessions';
import { api } from './client';

/** What a run does (C#: AgentSessionMode). */
export const AGENT_RUN_MODES = ['implement', 'propose', 'demo', 'design', 'ritual'] as const;
export type AgentRunMode = (typeof AGENT_RUN_MODES)[number];

/** A ritual's run has the two ritual ids and no item key; every other run has its work item's key. */
export interface AgentRunSubjectDto {
  title: string;
  itemKey: string | null;
  /** The design's file name, for a design run. */
  designName: string | null;
  ritualId: string | null;
  ritualRunId: string | null;
}

export interface AgentRunDto {
  id: string;
  mode: AgentRunMode;
  state: AgentSessionState;
  connectionName: string;
  projectKey: string;
  /** Null when the admin is not a member of the run's project: the run can't be opened. */
  subject: AgentRunSubjectDto | null;
  startedByName: string;
  startedLabel: string;
  /** Null while the run has not ended. */
  tookLabel: string | null;
  /** Why it ended, or when a live run last did something. Null when `subject` is. */
  text: string | null;
}

/** Newest first, 50 a page. `nextBefore` goes back as `before`; null on the last page. */
export interface AgentRunsDto {
  runs: AgentRunDto[];
  /** Every run the filter matches, not only this page's. */
  total: number;
  nextBefore: string | null;
}

export interface AgentRunsFilter {
  words?: string;
  connectionId?: string;
  mode?: string;
  state?: string;
}

const route = '/api/instance/agent-runs';

export function listAgentRuns(filter: AgentRunsFilter, before?: string): Promise<AgentRunsDto> {
  const search = new URLSearchParams();
  for (const [name, value] of Object.entries({ ...filter, before })) {
    if (value) search.set(name, value);
  }
  const text = search.toString();
  return api.get<AgentRunsDto>(text === '' ? route : `${route}?${text}`);
}

/** One run with its activities. 404 for a run of a project the admin is not a member of. */
export const getAgentRun = (id: string) =>
  api.get<AgentSessionDto>(`${route}/${encodeURIComponent(id)}`);
