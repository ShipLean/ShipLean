import type { ProjectDto } from '@shiplean/core/api/projects';
import type { MeetingAttachmentsProps } from '../features/meetings/slots/MeetingAttachments';
import type { MeetingAttendeesProps } from '../features/meetings/slots/MeetingAttendees';
import type { MeetingDiscussionProps } from '../features/meetings/slots/MeetingDiscussion';
import type { MeetingHeaderProps } from '../features/meetings/slots/MeetingHeader';
import type { MeetingHistoryProps } from '../features/meetings/slots/MeetingHistory';
import type { MeetingLinksPanelProps } from '../features/meetings/slots/MeetingLinksPanel';
import type { MeetingUnlinkedBannerProps } from '../features/meetings/slots/MeetingUnlinkedBanner';
import type { MeetingSummaryEditorProps } from '../features/meetings/slots/MeetingSummaryEditor';
import type { MeetingSummaryProps } from '../features/meetings/slots/MeetingSummary';
import type { MeetingTranscriptProps } from '../features/meetings/slots/MeetingTranscript';

// One meeting is ten slots; each reads the meeting itself. The page passes MeetingSummary its `editor` element (the
// MeetingSummaryEditor slot), so that prop is not part of what this returns.
export function meetingSlots(
  project: ProjectDto,
  meetingKey: string,
): {
  meetingHeader: MeetingHeaderProps;
  meetingSummary: Omit<MeetingSummaryProps, 'editor'>;
  meetingSummaryEditor: MeetingSummaryEditorProps;
  meetingAttendees: MeetingAttendeesProps;
  meetingLinksPanel: MeetingLinksPanelProps;
  meetingAttachments: MeetingAttachmentsProps;
  meetingTranscript: MeetingTranscriptProps;
  meetingUnlinked: Omit<MeetingUnlinkedBannerProps, 'onAddLink'>;
  meetingDiscussion: MeetingDiscussionProps;
  meetingHistory: MeetingHistoryProps;
} {
  const props = { project, meetingKey };
  return {
    meetingHeader: props,
    meetingSummary: props,
    meetingSummaryEditor: props,
    meetingAttendees: props,
    meetingLinksPanel: props,
    meetingAttachments: props,
    meetingTranscript: props,
    meetingUnlinked: props,
    meetingDiscussion: props,
    meetingHistory: props,
  };
}
