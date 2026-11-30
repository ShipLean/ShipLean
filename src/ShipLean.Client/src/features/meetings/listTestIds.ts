// Test ids of the Meetings list page; the C# mirror is TestSupport/TestIds/Meetings/MeetingsListTestIds.cs and
// MeetingTestIdsTests pins the two together.
export const meetingsListTestIds = {
  // The area's marker.
  area: 'meetings-list',
  // Filters
  search: 'meetings-search',
  from: 'meetings-filter-from',
  to: 'meetings-filter-to',
  attendee: 'meetings-filter-attendee',
  unlinked: 'meetings-filter-unlinked',
  clear: 'meetings-filter-clear',
  // List
  loading: 'meetings-loading',
  error: 'meetings-error',
  empty: 'meetings-empty',
  total: 'meetings-total',
  row: 'meetings-row',
  rowTitle: 'meetings-row-title',
  rowDate: 'meetings-row-date',
  rowAttendee: 'meetings-row-attendee',
  rowLinks: 'meetings-row-links',
  rowAttachments: 'meetings-row-attachments',
} as const;
