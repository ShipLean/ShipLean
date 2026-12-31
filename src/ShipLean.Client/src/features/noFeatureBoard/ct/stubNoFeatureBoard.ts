import type { NoFeatureBoardViewDto } from '@shiplean/core/api/views';
import { stubTaskboard, type TaskboardServer } from '../../taskboard/ct/stubApi';
import type { TaskboardMoveRequest } from '../../taskboard/taskboardApi';

// The part of Playwright's Page and Route these stubs use (the CT package does not re-export the types).
interface StubRoute {
  fulfill(response: { status: number; contentType?: string; body?: string }): Promise<void>;
  request(): { method(): string; url(): string; postDataJSON(): unknown };
}
interface Page {
  route(url: string, handler: (route: StubRoute) => Promise<void>): Promise<unknown>;
}

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

export interface NoFeatureBoardServer extends TaskboardServer {
  // Every body POSTed to the No Feature board moves endpoint.
  noFeatureMoves: TaskboardMoveRequest[];
  // GETs of the board asked for, and answered.
  noFeatureReads: number;
}

/** Stubs what the No Feature board makes: its GET and moves POST, and the Taskboard stub's preference, /api/me and work item routes. */
export async function stubNoFeatureBoard(
  page: Page,
  view: NoFeatureBoardViewDto,
  options: {
    saved?: unknown;
    // The first reads answer 500.
    failReads?: number;
    // Every read after the first never answers, so the board shows what the page itself did to it.
    holdLaterReads?: boolean;
    // Every move answers 409.
    conflict?: boolean;
  } = {},
): Promise<NoFeatureBoardServer> {
  const taskboard = await stubTaskboard(page, { ...view, sprintId: '' }, { saved: options.saved });
  const server: NoFeatureBoardServer = Object.assign(taskboard, {
    noFeatureMoves: [] as TaskboardMoveRequest[],
    noFeatureReads: 0,
  });
  await page.route('**/api/projects/*/no-feature-board', (route) => {
    server.noFeatureReads += 1;
    if (server.noFeatureReads <= (options.failReads ?? 0)) {
      return route.fulfill(json({ error: 'Broke.', code: 'server_error' }, 500));
    }
    if (options.holdLaterReads && server.noFeatureReads > 1) {
      return new Promise<void>(() => undefined);
    }
    return route.fulfill(json(view));
  });
  await page.route('**/api/projects/*/no-feature-board/moves', (route) => {
    server.noFeatureMoves.push(route.request().postDataJSON() as TaskboardMoveRequest);
    return route.fulfill(
      options.conflict
        ? json(
            { error: 'Changed by someone else.', code: 'conflict', current: {}, theirChanges: [] },
            409,
          )
        : json({
            written: { id: 'id', key: 'SHIP-182', revision: 2, changes: [], notices: [] },
            parentId: null,
            offerResolve: false,
          }),
    );
  });
  return server;
}
