import type { ReactNode } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { Markdown } from '../../../components/Markdown';
import { useItemMarkdown } from '../../feature/featureApi';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';
import { meetingsViewTestIds as ids } from '../viewTestIds';

export interface MeetingSummaryProps {
  project: ProjectDto;
  meetingKey: string;
  // The summary editor (MeetingSummaryEditor): rendered unconditionally below the summary text. It owns its own Edit
  // button and open state.
  editor: ReactNode;
}

// The summary as the server renders its Markdown, then the editor.
export function MeetingSummary({ meetingKey, editor }: MeetingSummaryProps) {
  const meeting = useMeeting(meetingKey).data;
  const summary = meeting?.summary ?? '';
  const rendered = useItemMarkdown(summary, undefined, summary !== '');
  return (
    <section data-testid={meetingsTestIds.slotMeetingSummary} className="grid gap-2">
      <h2 className="m-0 text-[length:var(--text-lg)] font-semibold text-ink">Summary</h2>
      {meeting && summary === '' ? (
        <p
          data-testid={ids.summaryEmpty}
          className="m-0 text-[length:var(--text-sm)] text-ink-muted"
        >
          No summary yet.
        </p>
      ) : null}
      {rendered.data ? (
        <div data-testid={ids.summaryText}>
          <Markdown html={rendered.data.html} />
        </div>
      ) : null}
      {editor}
    </section>
  );
}
