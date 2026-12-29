import type { AskHistoryLineDto } from '@shiplean/core/api/asks';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import type { FieldChange } from '@shiplean/core/api/persisted';
import type { UserRef } from '@shiplean/core/api/refs';
import type { HistoryDto, RevisionDto } from '@shiplean/core/api/workItems';

// The part of Playwright's Page and Route these stubs use (the CT package does not re-export the types).
interface StubRoute {
  fulfill(response: { status: number; contentType?: string; body?: string }): Promise<void>;
  request(): { method(): string; url(): string; postData(): string | null };
}
interface Page {
  route(url: string, handler: (route: StubRoute) => Promise<void>): Promise<unknown>;
}

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

export const attachment = (
  id: string,
  name: string,
  by: UserRef | null,
  sizeBytes = 2048,
): AttachmentDto => ({
  id,
  workItemId: 'w141',
  name,
  contentType: 'application/octet-stream',
  sizeBytes,
  uploadedBy: by,
  createdAt: '2026-10-20T09:00:00+00:00',
  createdLabel: '2 days ago',
  downloadUrl: `/api/attachments/${id}/content`,
  kind: 'file',
  replacedCount: 0,
  agentName: null,
  via: null,
  youTube: null,
  screenMockup: false,
  design: false,
});

export const videoAttachment = (
  id: string,
  name: string,
  by: UserRef | null,
  sizeBytes = 2048,
): AttachmentDto => ({
  ...attachment(id, name, by, sizeBytes),
  contentType: 'video/mp4',
  kind: 'video',
});

export const revision = (
  rev: number,
  changedBy: UserRef | null,
  changes: FieldChange[],
  extra: Partial<RevisionDto> = {},
): RevisionDto => ({
  rev,
  changedBy,
  changedAt: '2026-10-20T09:00:00+00:00',
  changedAtLabel: '2 days ago',
  origin: 'user',
  changes,
  agentName: null,
  webhook: null,
  ...extra,
});

export const change = (
  field: string,
  from: string | number | null,
  to: string | number | null,
  labels: [string, string] | null = [String(from), String(to)],
): FieldChange => ({
  field,
  from,
  to,
  fromLabel: labels ? labels[0] : null,
  toLabel: labels ? labels[1] : null,
});

/** Stubs the attachment, YouTube retry and history endpoints. `refuseNext` makes the next upload answer a 400 with that message. */
export async function stubSide(
  page: Page,
  me: UserRef,
  initial: AttachmentDto[],
  revisions: RevisionDto[],
  asks: AskHistoryLineDto[] = [],
) {
  let attachments = [...initial];
  const uploaded: string[] = [];
  const archived: string[] = [];
  let refuse: string | null = null;
  await page.route('**/api/work-items/*/attachments', (route) => {
    if (route.request().method() === 'GET') return route.fulfill(json(attachments));
    if (refuse) {
      const message = refuse;
      refuse = null;
      return route.fulfill(json({ error: message, code: 'validation' }, 400));
    }
    const name = /filename="([^"]+)"/.exec(route.request().postData() ?? '')?.[1] ?? '';
    uploaded.push(name);
    const created = {
      ...attachment(`a${attachments.length + 100}`, name, me),
      createdLabel: 'Just now',
    };
    attachments = [...attachments, created];
    return route.fulfill(json(created));
  });
  await page.route('**/api/attachments/*/archive', (route) => {
    const id = new URL(route.request().url()).pathname.split('/').slice(-2)[0] as string;
    archived.push(id);
    attachments = attachments.filter((a) => a.id !== id);
    return route.fulfill({ status: 204 });
  });
  // A YouTube retry puts the video back to sending, as the server does.
  const retried: string[] = [];
  await page.route('**/api/attachments/*/youtube/retry', (route) => {
    const id = new URL(route.request().url()).pathname.split('/').slice(-3)[0] as string;
    retried.push(id);
    attachments = attachments.map((a) =>
      a.id === id
        ? {
            ...a,
            youTube: {
              state: 'pending',
              url: null,
              privacy: null,
              failure: null,
              warning: null,
              deletedLabel: null,
            },
          }
        : a,
    );
    return route.fulfill({ status: 204 });
  });
  await page.route('**/api/work-items/*/history', (route) =>
    route.fulfill(json({ revisions, asks } satisfies HistoryDto)),
  );
  return {
    uploaded,
    archived,
    retried,
    refuseNext: (message: string) => {
      refuse = message;
    },
  };
}
