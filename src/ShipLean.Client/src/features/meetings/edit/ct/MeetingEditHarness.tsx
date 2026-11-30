import { MeetingSummaryEditor } from '../../slots/MeetingSummaryEditor';
import { MeetingTranscript } from '../../slots/MeetingTranscript';
import { project } from '../../../workItem/ct/WorkItemFormHarness';

// The transcript view and the summary editor, mounted as the meeting page will.
export function MeetingEditHarness({ meetingKey }: { meetingKey: string }) {
  return (
    <>
      <MeetingSummaryEditor project={project} meetingKey={meetingKey} />
      <MeetingTranscript project={project} meetingKey={meetingKey} />
    </>
  );
}
