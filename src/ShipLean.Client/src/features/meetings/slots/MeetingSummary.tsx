import { useState, type ReactNode } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { Markdown } from '../../../components/Markdown';
import { useItemMarkdown } from '../../feature/featureApi';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';
import { meetingsViewTestIds as ids } from '../viewTestIds';
import { SummaryModeToggle } from './SummaryModeToggle';

export interface MeetingSummaryEditorState {
  editing: boolean;
  close: () => void;
}

export interface MeetingSummaryProps {
  project: ProjectDto;
  meetingKey: string;
  // The summary editor (MeetingSummaryEditor), given whether the Edit side of the header toggle is on and how to turn it off.
  editor: (state: MeetingSummaryEditorState) => ReactNode;
}

// The summary as the server renders its Markdown, with a View | Edit toggle in its header. Edit swaps the text for the editor.
export function MeetingSummary({ meetingKey, editor }: MeetingSummaryProps) {
  const meeting = useMeeting(meetingKey).data;
  const [editing, setEditing] = useState(false);
  const summary = meeting?.summary ?? '';
  const rendered = useItemMarkdown(summary, undefined, summary !== '');
  const showEditing = editing && meeting !== undefined;
  return (
    <section data-testid={meetingsTestIds.slotMeetingSummary} className="grid gap-2">
      <header className="flex min-h-6 items-center gap-2">
        <h2 className="m-0 flex-1 text-[length:var(--text-md)] font-semibold text-ink">Summary</h2>
        {meeting ? <SummaryModeToggle editing={showEditing} onChange={setEditing} /> : null}
      </header>
      {showEditing ? null : (
        <>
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
        </>
      )}
      {editor({ editing: showEditing, close: () => setEditing(false) })}
    </section>
  );
}
