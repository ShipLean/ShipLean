// The one way the clients talk to the API. It sends the per-tab client header and the host's credentials, throws
// ApiRequestError for any non-2xx, and tells the host when the session is lost.
import { platform } from '../platform';

// The error body every endpoint returns (C#: ShipLean.Contracts.Errors.ApiError and ApiErrorCodes).
export const apiErrorCodes = [
  'not_found',
  'ambiguous',
  'conflict',
  'out_of_scope',
  'blocked',
  'needs_confirmation',
  'validation',
  'not_configured',
  'unauthorized',
  'forbidden',
  'rate_limited',
  'session_ended',
  'password_change_required',
  'internal_error',
  'slug_taken',
  'link_invalid_url',
  'link_duplicate',
  'not_markdown',
  'not_video',
  'not_html',
  'markdown_too_large',
  'repository_taken',
  'no_repo_url',
  'not_member',
  'intake_on',
  'not_task_or_bug',
  'repo_unreadable',
  'bad_sha',
  'meetings_disabled',
  'external_id_taken',
  'design_disabled',
  'design_review_disabled',
  'not_a_design',
  'design_agent_busy',
  'rituals_disabled',
  'state_locked',
  'sprints_disabled',
  'findings_disabled',
] as const;

export type ApiErrorCode = (typeof apiErrorCodes)[number];

export interface ApiError {
  error: string;
  code: ApiErrorCode;
  // The request field at fault; absent when no single field is.
  field?: string;
}

export function isApiError(value: unknown): value is ApiError {
  if (typeof value !== 'object' || value === null) return false;
  const candidate = value as Record<string, unknown>;
  return (
    typeof candidate.error === 'string' &&
    typeof candidate.code === 'string' &&
    (candidate.field === undefined || typeof candidate.field === 'string') &&
    (apiErrorCodes as readonly string[]).includes(candidate.code)
  );
}

export class ApiRequestError extends Error {
  constructor(
    message: string,
    public readonly status: number,
    public readonly code: ApiErrorCode,
    // The whole parsed error body, for codes whose body carries more than { code, error } (a 409's ConflictDto).
    public readonly body?: unknown,
  ) {
    super(message);
  }
}

/** A refused state change of an item a board automation holds. Its 409 body is a plain ApiError, not a stale write's. */
export function isStateLocked(error: unknown): boolean {
  return error instanceof ApiRequestError && error.code === 'state_locked';
}

// Names this tab to the server (C#: ClientHeader.Name), which stamps it on the events a request causes so the tab can
// ignore its own. Once per page load, never stored: a reload is a new client.
export const CLIENT_HEADER = 'X-ShipLean-Client';
// randomUUID exists only in secure contexts (not on a self-hosted install over plain HTTP); getRandomValues always does.
export function newClientId(): string {
  if (typeof crypto.randomUUID === 'function') return crypto.randomUUID();
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  return Array.from(bytes, (b) => b.toString(16).padStart(2, '0')).join('');
}
export const clientId = newClientId();

// Every call asks for JSON. An identity proxy in front of ShipLean reads that as a script's request: when its own
// session has lapsed it answers 401 (oauth2-proxy does), which reaches onUnauthorized, instead of a redirect to the
// identity provider that fetch can't follow and that leaves a sign-in cookie behind on every call. A proxy that
// redirects all the same is caught by signInRedirect.
export const ACCEPT_JSON = { Accept: 'application/json' } as const;

/** The error a refused answer carries, read from its body text; a body that isn't an ApiError is a plain failure. */
export function errorFromText(status: number, text: string): ApiRequestError {
  try {
    const body: unknown = JSON.parse(text);
    if (isApiError(body)) return new ApiRequestError(body.error, status, body.code, body);
  } catch {
    // not JSON: handled below
  }
  return new ApiRequestError(`Request failed (${status})`, status, 'internal_error');
}

async function errorOf(response: Response): Promise<ApiRequestError> {
  return errorFromText(response.status, await response.text().catch(() => ''));
}

/** Tells the host when a refusal means the session is lost. A sign-in call's 401 or 400 is a refusal, not a lost session. */
export function reportLostSession(error: ApiRequestError, signIn: boolean): ApiRequestError {
  if (signIn) return error;
  if (error.code === 'session_ended') platform().onUnauthorized('session_ended');
  else if (error.code === 'password_change_required')
    platform().onUnauthorized('password_change_required');
  else if (error.status === 401) platform().onUnauthorized('unauthorized');
  return error;
}

/** The server's request cap answers 413 with no body: that is `tooLarge`; a 413 that carries an error keeps it. */
export function orTooLarge(error: ApiRequestError, tooLarge: string): ApiRequestError {
  return error.status === 413 && error.code === 'internal_error'
    ? new ApiRequestError(tooLarge, 413, 'validation')
    : error;
}

/** The headers every form request carries, whether it goes by fetch or by XMLHttpRequest. */
export function formHeaders(): Record<string, string> {
  return { ...platform().authHeaders(), ...ACCEPT_JSON, [CLIENT_HEADER]: clientId };
}

/** What a 2xx answer's body text is: nothing, or the JSON a caller asked for. */
export function parseBody<T>(status: number, text: string): T {
  if (status === 204 || text === '') return undefined as T;
  try {
    return JSON.parse(text) as T;
  } catch {
    // e.g. the SPA fallback answering a mistyped /api path with index.html
    throw new ApiRequestError('The server sent an unreadable response.', status, 'internal_error');
  }
}

// Every non-2xx throws an ApiRequestError, and a lost session goes to the host; JSON and multipart requests share this.
// A sign-in call's 401 or 400 is a refusal, not a lost session, so it never tells the host.
async function refuse(response: Response, signIn: boolean): Promise<ApiRequestError> {
  return reportLostSession(await errorOf(response), signIn);
}

// With redirect 'manual' the browser hands back an unreadable "opaqueredirect" response instead of following. The API
// never redirects, so this is an identity proxy whose session has lapsed: a lost session, which no retry can fix. A
// page load can go through the proxy's sign-in, so the host is told as for a 401.
function signInRedirect(response: Response, signIn: boolean): ApiRequestError | undefined {
  if (response.type !== 'opaqueredirect') return undefined;
  if (!signIn) platform().onUnauthorized('unauthorized');
  return new ApiRequestError('Your session ended. Sign in again.', 401, 'unauthorized');
}

async function readBody<T>(response: Response): Promise<T> {
  return parseBody<T>(response.status, await response.text());
}

export interface RequestOptions {
  signal?: AbortSignal;
  // A sign-in call (the device-session exchange): its refusal never reaches the host's onUnauthorized.
  signIn?: boolean;
}

async function request<T>(
  method: string,
  path: string,
  body: unknown,
  options: RequestOptions = {},
): Promise<T> {
  const host = platform();
  const headers: Record<string, string> = {
    ...host.authHeaders(),
    ...ACCEPT_JSON,
    [CLIENT_HEADER]: clientId,
  };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const response = await fetch(host.apiOrigin() + path, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
    credentials: host.credentials(),
    redirect: host.redirect(),
    signal: options.signal,
  });
  const signIn = options.signIn === true;
  const redirected = signInRedirect(response, signIn);
  if (redirected) throw redirected;
  if (!response.ok) throw await refuse(response, signIn);
  return readBody<T>(response);
}

/**
 * Sends multipart form data; the browser sets the form's content type and boundary. Errors and lost sessions are
 * the JSON requests'. The server's request cap answers 413 with no body, so `tooLarge` is the message for that.
 */
export async function sendForm<T>(
  method: string,
  path: string,
  form: FormData,
  tooLarge: string,
): Promise<T> {
  const host = platform();
  const response = await fetch(host.apiOrigin() + path, {
    method,
    headers: formHeaders(),
    body: form,
    credentials: host.credentials(),
    redirect: host.redirect(),
  });
  const redirected = signInRedirect(response, false);
  if (redirected) throw redirected;
  if (!response.ok) throw orTooLarge(await refuse(response, false), tooLarge);
  return readBody<T>(response);
}

export const api = {
  get: <T>(path: string, options?: RequestOptions) => request<T>('GET', path, undefined, options),
  post: <T>(path: string, body?: unknown, options?: RequestOptions) =>
    request<T>('POST', path, body, options),
  put: <T>(path: string, body?: unknown, options?: RequestOptions) =>
    request<T>('PUT', path, body, options),
  patch: <T>(path: string, body?: unknown, options?: RequestOptions) =>
    request<T>('PATCH', path, body, options),
  delete: <T>(path: string, options?: RequestOptions) =>
    request<T>('DELETE', path, undefined, options),
};
