import { useState, type FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { MeetingTextEditor } from '../edit/MeetingTextEditor';
import { meetingsEditTestIds as ids } from '../editTestIds';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';

export interface MeetingSummaryEditorProps {
  project: ProjectDto;
  meetingKey: string;
}

// The summary's Edit button and editor. It owns its open state; MeetingSummary renders it below the summary text.
export const MeetingSummaryEditor: FunctionComponent<MeetingSummaryEditorProps> = ({
  project,
  meetingKey,
}) => {
  const meeting = useMeeting(meetingKey);
  const [editing, setEditing] = useState(false);
  return (
    <div data-testid={meetingsTestIds.slotMeetingSummaryEditor}>
      {meeting.data && editing ? (
        <MeetingTextEditor
          projectId={project.id}
          meetingKey={meetingKey}
          field="summary"
          text={meeting.data.summary ?? ''}
          revision={meeting.data.revision}
          onClose={() => setEditing(false)}
        />
      ) : null}
      {meeting.data && !editing ? (
        <button
          type="button"
          data-testid={ids.summaryEdit}
          className="cursor-pointer rounded-control border border-edge bg-panel px-3 py-1 text-[length:var(--text-sm)] touch:min-h-(--touch-target)"
          onClick={() => setEditing(true)}
        >
          Edit
        </button>
      ) : null}
    </div>
  );
};
