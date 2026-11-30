import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { MeetingTextEditor } from '../edit/MeetingTextEditor';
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
  return (
    <div data-testid={meetingsTestIds.slotMeetingSummaryEditor}>
      {meeting.data ? (
        <MeetingTextEditor
          projectId={project.id}
          meetingKey={meetingKey}
          field="summary"
          text={meeting.data.summary ?? ''}
          revision={meeting.data.revision}
        />
      ) : null}
    </div>
  );
};
