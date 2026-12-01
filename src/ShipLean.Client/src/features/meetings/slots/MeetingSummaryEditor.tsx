import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { MeetingTextEditor } from '../edit/MeetingTextEditor';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';

export interface MeetingSummaryEditorProps {
  project: ProjectDto;
  meetingKey: string;
}

export interface MeetingSummaryEditorOpenProps extends MeetingSummaryEditorProps {
  /** Whether the Summary header's Edit side is on (MeetingSummary owns it). */
  editing: boolean;
  onClose: () => void;
}

// The summary editor: the text editor and its overwrite dialog, shown while the Summary header's toggle is on Edit.
export const MeetingSummaryEditor: FunctionComponent<MeetingSummaryEditorOpenProps> = ({
  project,
  meetingKey,
  editing,
  onClose,
}) => {
  const meeting = useMeeting(meetingKey);
  return (
    <div data-testid={meetingsTestIds.slotMeetingSummaryEditor}>
      {meeting.data && editing ? (
        <MeetingTextEditor
          projectId={project.id}
          meetingKey={meetingKey}
          field="summary"
          text={meeting.data.summary ?? ''}
          revision={meeting.data.revision}
          onClose={onClose}
        />
      ) : null}
    </div>
  );
};
