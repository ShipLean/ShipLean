/** How a Cursor connection authenticates as the person who started a session (C#: CursorAuthModes). */
export type CursorAuth = 'serviceAccount' | 'sharedKey';

/** The settings of a cursor-cloud connection (C#: CursorConnectionSettings). */
export interface CursorConnectionSettings {
  apiOrigin: string;
  auth: CursorAuth;
  pool: string | null;
  defaultModel: string | null;
  agentOrigin: string | null;
  autoCreatePr: boolean;
  demoCapable: boolean;
  maxLiveSessionsPerProject: number;
}

/** One model Cursor offers a connection's key (C#: CursorModelDto). */
export interface CursorModelDto {
  id: string;
  name: string;
}

export const connectionTypes = {
  linearCompatible: 'linear-compatible',
  cursorCloud: 'cursor-cloud',
} as const;

/** GET api/instance/agent-connections (C#: AgentConnectionDto). A secret, token or key is never in it, only its last four characters. */
export interface AgentConnectionDto {
  id: string;
  type: string;
  name: string;
  receiverUrl: string;
  signingSecretLast4: string;
  callbackTokenLast4: string;
  createdAt: string;
  updatedAt: string;
  archivedAt: string | null;
  /** Set on a cursor-cloud connection only; the server always sends both, null on any other type. */
  cursor?: CursorConnectionSettings | null;
  apiKeyLast4?: string | null;
}

/** The answer to creating a connection or regenerating a key (C#: AgentConnectionIssuedDto): the plaintext, once. */
export interface AgentConnectionIssuedDto {
  connection: AgentConnectionDto;
  signingSecret: string | null;
  callbackToken: string | null;
}

/** The body of creating or editing a connection (C#: AgentConnectionPut). */
export interface AgentConnectionPut {
  name: string;
  receiverUrl: string;
  /** Defaults to linear-compatible when left out. */
  type?: string;
  cursor?: CursorConnectionSettings | null;
  /** Write-only; null on an edit keeps the saved key. */
  apiKey?: string | null;
}

/** GET api/instance/agent-connections/{id}/health (C#: AgentConnectionHealthDto). */
export interface AgentConnectionHealth {
  lastDeliveredAt: string | null;
  lastDeliveredLabel: string | null;
  failedLast24h: number;
  lastFailedAt: string | null;
  lastFailedLabel: string | null;
  lastError: string | null;
}

/** POST api/instance/agent-connections/{id}/test (C#: AgentConnectionTestDto). Reached is true for any HTTP answer. */
export interface AgentConnectionTest {
  reached: boolean;
  httpStatus: number | null;
  error: string | null;
  durationMs: number;
}

/** What the show-once dialog holds: the connection's name and whichever of the two were just made. */
export interface ShownOnce {
  name: string;
  signingSecret: string | null;
  callbackToken: string | null;
}

export const shownOf = (issued: AgentConnectionIssuedDto): ShownOnce => ({
  name: issued.connection.name,
  signingSecret: issued.signingSecret,
  callbackToken: issued.callbackToken,
});

/** The form is ready to send: both fields have text. The server validates the rest. */
export const isComplete = (put: AgentConnectionPut) =>
  put.name.trim().length > 0 && put.receiverUrl.trim().length > 0;
