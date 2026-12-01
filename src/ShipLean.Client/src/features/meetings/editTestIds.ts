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
  // The summary's View | Edit toggle: the Edit side (summaryEdit) and the View side.
  summaryEdit: 'meeting-summary-edit',
  summaryView: 'meeting-summary-view',
  // The collapsed transcript's "<n> lines · <m> words" and its dashed opening line.
  transcriptCounts: 'meeting-transcript-counts',
  transcriptPreview: 'meeting-transcript-preview',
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
  // Display and editor extras: the rows, a speaker, a redaction chip, the editor's warning box, Redact selection and
  // what is selected, the dialog's change preview and its change count.
  transcriptRow: 'meeting-transcript-row',
  transcriptSpeaker: 'meeting-transcript-speaker',
  redactedMark: 'meeting-transcript-redacted',
  editWarningBox: 'meeting-edit-warning-box',
  redactSelection: 'meeting-edit-redact-selection',
  selectionInfo: 'meeting-edit-selection',
  warningDiff: 'meeting-edit-warning-diff',
  warningCount: 'meeting-edit-warning-count',
  // What the editor says when it could not save.
  conflictMessage: 'meeting-edit-conflict',
  saveError: 'meeting-edit-error',
} as const;
