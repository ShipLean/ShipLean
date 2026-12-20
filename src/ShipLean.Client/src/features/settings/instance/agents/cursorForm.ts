import { useQuery } from '@tanstack/react-query';
import { getCursorModels } from './agentsApi';
import { connectionTypes, type AgentConnectionPut, type CursorConnectionSettings } from './model';

export const cursorOrigin = 'https://api.cursor.com';

/** What a new Cursor connection starts with (the server's defaults: C#: CursorConnectionSettings). */
export const defaultCursor: CursorConnectionSettings = {
  apiOrigin: cursorOrigin,
  auth: 'serviceAccount',
  pool: null,
  defaultModel: null,
  agentOrigin: null,
  autoCreatePr: true,
  demoCapable: false,
  maxLiveSessionsPerProject: 5,
};

export const isCursor = (type: string | undefined) => type === connectionTypes.cursorCloud;

/** The models Cursor offers this connection's key; only asked for once the connection exists. */
export const useCursorModels = (id: string | undefined) =>
  useQuery({
    // Outside the connections list key on purpose: a list refetch must not call Cursor. Cursor's models rarely change.
    queryKey: ['instance', 'cursor-models', id],
    staleTime: 5 * 60_000,
    queryFn: () => getCursorModels(id ?? ''),
    enabled: id !== undefined,
  });

/** The text of a Cursor connection's row beneath its name: the endpoint and the pool (or Cursor's cloud). */
export const endpointText = (cursor: CursorConnectionSettings) =>
  `${cursor.apiOrigin.replace(/^https?:\/\//, '').replace(/\/$/, '')} · ${
    cursor.pool === null ? 'Cursor cloud' : `pool ${cursor.pool}`
  }`;

/** The form can be sent: a name, and for a new Cursor connection a key. The server validates the rest. */
export function isFormComplete(put: AgentConnectionPut, keyRequired: boolean): boolean {
  if (put.name.trim().length === 0) return false;
  if (!isCursor(put.type)) return put.receiverUrl.trim().length > 0;
  return !keyRequired || (put.apiKey ?? '').trim().length > 0;
}

/** The body to send: trimmed, with blank optional settings as null. A Cursor connection's receiver URL is its API origin. */
export function toPut(put: AgentConnectionPut): AgentConnectionPut {
  const name = put.name.trim();
  if (!isCursor(put.type) || !put.cursor) return { name, receiverUrl: put.receiverUrl.trim() };
  const blank = (v: string | null) => (v === null || v.trim() === '' ? null : v.trim());
  const key = (put.apiKey ?? '').trim();
  return {
    name,
    type: connectionTypes.cursorCloud,
    receiverUrl: put.cursor.apiOrigin,
    cursor: {
      ...put.cursor,
      pool: blank(put.cursor.pool),
      defaultModel: blank(put.cursor.defaultModel),
      agentOrigin: blank(put.cursor.agentOrigin),
    },
    apiKey: key === '' ? null : key,
  };
}
