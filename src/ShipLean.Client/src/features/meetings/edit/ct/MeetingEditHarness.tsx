import { MeetingSummary } from '../../slots/MeetingSummary';
import { MeetingSummaryEditor } from '../../slots/MeetingSummaryEditor';
import { MeetingTranscript } from '../../slots/MeetingTranscript';
import { project } from '../../../workItem/ct/WorkItemFormHarness';

// The summary (with its View | Edit toggle and editor) and the transcript view, mounted as the meeting page does.
export function MeetingEditHarness({ meetingKey }: { meetingKey: string }) {
  return (
    <>
      <MeetingSummary
        project={project}
        meetingKey={meetingKey}
        editor={({ editing, close }) => (
          <MeetingSummaryEditor
            project={project}
            meetingKey={meetingKey}
            editing={editing}
            onClose={close}
          />
        )}
      />
      <MeetingTranscript project={project} meetingKey={meetingKey} />
    </>
  );
}
