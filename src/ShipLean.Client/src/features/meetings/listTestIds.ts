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
  all: 'meetings-filter-all',
  unlinked: 'meetings-filter-unlinked',
  rowSummary: 'meetings-row-summary',
  rowLength: 'meetings-row-length',
  clear: 'meetings-filter-clear',
  queueCount: 'meetings-queue-count',
  count: 'meetings-count',
  filtersButton: 'meetings-filters-button',
  dateFilters: 'meetings-date-filters',
  // List
  loading: 'meetings-loading',
  error: 'meetings-error',
  empty: 'meetings-empty',
  copyPrompt: 'meetings-copy-prompt',
  noMatch: 'meetings-no-match',
  foot: 'meetings-foot',
  total: 'meetings-total',
  row: 'meetings-row',
  week: 'meetings-week',
  rowKey: 'meetings-row-key',
  rowNoLinks: 'meetings-row-no-links',
  rowTitle: 'meetings-row-title',
  rowDate: 'meetings-row-date',
  rowAttendee: 'meetings-row-attendee',
  rowLinks: 'meetings-row-links',
  rowAttachments: 'meetings-row-attachments',
  rowMark: 'meetings-row-mark',
  docsLink: 'meetings-docs-link',
} as const;
