// Test ids of the c2b task (SHIP Meetings, wave 1): this task fills the block and its C# mirror
// TestSupport/TestIds/Meetings/MeetingsLinksTestIds.cs; MeetingTestIdsTests pins the two together.
export const meetingsLinksTestIds = {
  // The area's marker (kept in step with the C# class).
  area: 'meetings-links',
  // Shown under the Links editor when a link write is refused (a stale revision, Meetings turned off).
  linksSaveError: 'meetings-links-save-error',
  // The banner on a meeting with no links, its + Add link, and the Discussion slot under the transcript.
  unlinkedBanner: 'meeting-unlinked',
  unlinkedAddLink: 'meeting-unlinked-add-link',
  slotMeetingDiscussion: 'slot-meetingDiscussion',
} as const;
