import { api, ApiRequestError, clientId } from '@shiplean/core/api/client';
import { createProjectConnection } from './connection';
import { createRealtime } from './createRealtime';

// The tab's one real-time client. The connection is made when the first project is wanted, not on import.
export const realtime = createRealtime({
  connect: () => createProjectConnection(),
  ownClientId: clientId,
  // Any API call answers a lost session the way the whole app does: 401 session_ended, password_change_required or a
  // plain 401 (an identity proxy's sign-in redirect included) each send the browser to the sign-in page in the right
  // state (api/client.ts). Any other failure, such as no network, says nothing about the session.
  confirmSession: () =>
    api.get('/api/me').then(
      () => true,
      (error: unknown) =>
        !(
          error instanceof ApiRequestError &&
          (error.status === 401 || error.code === 'password_change_required')
        ),
    ),
});
