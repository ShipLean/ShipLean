// Test ids of the c2a task (SHIP Meetings, wave 1): this task fills the block and its C# mirror
// TestSupport/TestIds/Meetings/MeetingsViewTestIds.cs; MeetingTestIdsTests pins the two together.
export const meetingsViewTestIds = {
  area: 'meetings-view',
  // Header
  headerTitle: 'meeting-header-title',
  headerDate: 'meeting-header-date',
  headerTime: 'meeting-header-time',
  headerAdded: 'meeting-header-added',
  headerAddedBy: 'meeting-header-added-by',
  headerAddedVia: 'meeting-header-added-via',
  headerAddedAt: 'meeting-header-added-at',
  headerDuration: 'meeting-header-duration',
  headerSource: 'meeting-header-source',
  // Summary
  summaryText: 'meeting-summary-text',
  summaryEmpty: 'meeting-summary-empty',
  // Attendees
  attendee: 'meeting-attendee',
  attendeeMember: 'meeting-attendee-member',
  attendeeText: 'meeting-attendee-text',
  attendeeMatch: 'meeting-attendee-match',
  attendeeSearch: 'meeting-attendee-search',
  attendeeOption: 'meeting-attendee-option',
  attendeeSuggested: 'meeting-attendee-suggested',
  attendeeKeepText: 'meeting-attendee-keep-text',
  attendeesHint: 'meeting-attendees-hint',
  headerKey: 'meeting-header-key',
  attendeeMakeText: 'meeting-attendee-make-text',
  attendeesConflict: 'meeting-attendees-conflict',
  attendeesError: 'meeting-attendees-error',
} as const;
