// Test ids of the c3 task (SHIP Meetings, wave 1): the transcript view and the text editors. The C# mirror is
// TestSupport/TestIds/Meetings/MeetingsEditTestIds.cs; MeetingTestIdsTests pins the two together.
export const meetingsEditTestIds = {
  // The area's marker.
  area: 'meetings-edit',
  // The transcript: its toggle, its text, the Edit button and the line saying who last edited it.
  transcriptToggle: 'meeting-transcript-toggle',
  transcriptText: 'meeting-transcript-text',
  transcriptEdit: 'meeting-transcript-edit',
  transcriptEditedLine: 'meeting-transcript-edited',
  // The summary's Edit button.
  summaryEdit: 'meeting-summary-edit',
  // Each text editor (transcript, summary): the field, Save and Cancel.
  transcriptInput: 'meeting-transcript-input',
  transcriptSave: 'meeting-transcript-save',
  transcriptCancel: 'meeting-transcript-cancel',
  summaryInput: 'meeting-summary-input',
  summarySave: 'meeting-summary-save',
  summaryCancel: 'meeting-summary-cancel',
  // The warning dialog before an overwrite, its text, and its two answers.
  warningDialog: 'meeting-edit-warning',
  warningText: 'meeting-edit-warning-text',
  warningConfirm: 'meeting-edit-warning-confirm',
  warningCancel: 'meeting-edit-warning-cancel',
  // What the editor says when it could not save.
  conflictMessage: 'meeting-edit-conflict',
  saveError: 'meeting-edit-error',
} as const;
