import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { formatSize } from '../../workItem/side/fileSize';
import { PanelHeading } from '../side/PanelHeading';
import { attachmentTestIds as ids } from '../testIds';
import { videoExtension, videoLength } from './videoLength';

export interface VideoMeta {
  durationSeconds: number;
  width: number;
  height: number;
}

// About this video: what the server knows, and the length and picture once the browser has read the file's head ("—"
// until then, and when it can't play it).
export function VideoFacts({
  attachment,
  meta,
}: {
  attachment: AttachmentDto;
  meta: VideoMeta | null;
}) {
  const who = attachment.agentName
    ? `${attachment.agentName} (agent)`
    : (attachment.uploadedBy?.name ?? 'Jira import');
  const rows: [label: string, value: string, testId?: string][] = [
    ['Type', videoExtension(attachment.name)],
    ['Length', meta ? videoLength(meta.durationSeconds) : '—', ids.videoLength],
    ['Picture', meta ? `${meta.width} × ${meta.height}` : '—', ids.videoPicture],
    ['File size', formatSize(attachment.sizeBytes)],
    ['Uploaded', `${who}, ${attachment.createdLabel}`],
  ];
  return (
    <section data-testid={ids.videoAbout} aria-label="About this video" className="grid gap-1">
      <PanelHeading>About this video</PanelHeading>
      <dl className="m-0 grid grid-cols-[auto_minmax(0,1fr)] gap-x-3 gap-y-1 text-[length:var(--text-sm)]">
        {rows.map(([label, value, testId]) => (
          <div key={label} className="contents">
            <dt className="text-ink-muted">{label}</dt>
            <dd data-testid={testId} className="m-0 min-w-0 break-words tabular-nums">
              {value}
            </dd>
          </div>
        ))}
      </dl>
    </section>
  );
}
