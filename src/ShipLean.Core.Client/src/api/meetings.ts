// Meetings: a project's recorded meetings. C#: ShipLean.Contracts.Meetings. Nothing is omitted on the wire: absent values are
// null and lists are []. Timestamps are ISO 8601 strings with a UTC offset, each next to a server-formatted label. A project with
// Meetings off refuses every call here with the ApiError code `meetings_disabled`.
import { api } from './client';

/** The tool a meeting came from (C# MeetingSource). `other` is any tool ShipLean doesn't know; a new provider is added here and in C#. */
export type MeetingSource = 'plaud' | 'scribeworks' | 'other';

/** Every source in the order a picker lists them. */
export const meetingSources: readonly MeetingSource[] = ['plaud', 'scribeworks', 'other'];

/** The source's name as shown ("Plaud"). */
export const meetingSourceLabels: Readonly<Record<MeetingSource, string>> = {
  plaud: 'Plaud',
  scribeworks: 'ScribeWorks',
  other: 'Other',
};

/** One attendee. `name` is the speaker as transcribed; `memberId` and `memberName` are set together when a project member. */
export interface MeetingAttendeeDto {
  position: number;
  name: string;
  memberId: string | null;
  memberName: string | null;
}

export interface MeetingDto {
  key: string;
  title: string;
  startedAt: string;
  startedAtLabel: string;
  /** The day with its year in the viewer's zone ("Wed 21 Oct 2026"). */
  startedDayLabel: string;
  /** Start and end ("14:10–14:55"); the end is the start plus `durationMinutes`, absent without one. */
  timeRangeLabel: string;
  /** The start in the viewer's zone as a date input holds it ("2026-10-21"). */
  startedDate: string;
  /** The start in the viewer's zone as a time input holds it ("14:10"). */
  startedTime: string;
  durationMinutes: number | null;
  source: MeetingSource | null;
  /** The meeting's ID in the tool it came from, such as a recording ID; unique among a project's meetings. */
  externalId: string | null;
  /** The original in its tool (a Plaud or ScribeWorks recording's page), set when the source has a deep link and there is an external ID. */
  externalUrl: string | null;
  /** Markdown. */
  summary: string | null;
  /** Null unless asked for (`includeTranscript`); `hasTranscript` says whether there is one. */
  transcript: string | null;
  hasTranscript: boolean;
  transcriptEditedAt: string | null;
  /** When it was overwritten, in the viewer's zone ("Tue 20 Oct, 08:30"). */
  transcriptEditedAtLabel: string | null;
  /** Display name of whoever last overwrote the transcript. */
  transcriptEditedBy: string | null;
  /** Who recorded the meeting: the person, or the agent's name when an agent did. */
  addedByName: string | null;
  /** The MCP tool it arrived through (`add_meeting`); null when added over the API. */
  addedVia: string | null;
  addedAtLabel: string;
  attendees: MeetingAttendeeDto[];
  linkCount: number;
  attachmentCount: number;
  /** The revision a PATCH sends back. */
  revision: number;
  openUrl: string;
  /** Non-blank lines of the transcript; null when there is none. Sent with the text left out. */
  transcriptLineCount: number | null;
  transcriptWordCount: number | null;
  /** About the first 100 characters of the transcript, for the collapsed view. */
  transcriptPreview: string | null;
}

export interface MeetingListItemDto {
  key: string;
  title: string;
  startedAt: string;
  startedAtLabel: string;
  /** The week heading in the viewer's zone ("This week · 30 Nov – 6 Dec", "23–29 Nov"); consecutive rows share it. */
  weekLabel: string;
  /** The summary's first line (at most 140 characters), null without a summary. */
  summaryLine: string | null;
  durationMinutes: number | null;
  source: MeetingSource | null;
  /** The meeting's ID in the tool it came from, such as a recording ID; unique among a project's meetings. */
  externalId: string | null;
  attendees: MeetingAttendeeDto[];
  linkCount: number;
  attachmentCount: number;
}

/**
 * Newest first; `total` counts every match. `textAttendees` are the distinct names kept as text across the project's meetings
 * (not just the matches), A to Z, at most 200: the attendee filter's "kept as text" group, sent back as `attendee`.
 */
export interface MeetingListDto {
  items: MeetingListItemDto[];
  total: number;
  textAttendees: string[];
}

export interface AddMeetingRequest {
  title: string;
  startedAt: string;
  durationMinutes: number | null;
  /** Any case is accepted ("Plaud"); another value is a validation error. */
  source: MeetingSource | null;
  /** Optional; one another meeting of the project already has is a 409 `external_id_taken` naming it. Blank clears it on an update. */
  externalId?: string | null;
  transcript: string | null;
  summary: string | null;
  /** Names as transcribed; the server matches each to a project member. */
  attendees: string[] | null;
}

/** `matched` means exactly one member fit; `candidates` is how many fit (0 or 2 and more stay text). */
export interface AttendeeMatchDto {
  name: string;
  matched: boolean;
  memberId: string | null;
  memberName: string | null;
  candidates: number;
}

export interface AddMeetingResultDto {
  meeting: MeetingDto;
  attendeeMatches: AttendeeMatchDto[];
}

/** Sets the attendee at `position` to a project member, or back to text when `memberId` is null. */
export interface MeetingAttendeeChange {
  position: number;
  memberId: string | null;
}

/** A null field is left as it is. A transcript or summary change is a hard overwrite that cannot be undone. */
export interface UpdateMeetingRequest {
  revision: number;
  title: string | null;
  startedAt: string | null;
  durationMinutes: number | null;
  /** `''` clears it. */
  source: MeetingSource | '' | null;
  /** Optional; one another meeting of the project already has is a 409 `external_id_taken` naming it. Blank clears it on an update. */
  externalId?: string | null;
  summary: string | null;
  transcript: string | null;
  attendees: MeetingAttendeeChange[] | null;
  /**
   * The start as a day and time of day ("2026-10-21", "14:10") in the viewer's zone, for a form that holds no instant. Send both
   * or neither, and not with `startedAt`.
   */
  startedLocalDate?: string | null;
  startedLocalTime?: string | null;
}

/** A meeting on the other end of a link; never the transcript. */
export interface LinkedMeetingDto {
  key: string;
  title: string;
  startedAt: string;
  startedAtLabel: string;
  summary: string | null;
}

export interface MeetingFilter {
  /** UTC ISO instants. */
  from?: string;
  to?: string;
  attendee?: string;
  unlinked?: boolean;
  words?: string;
  /** An exact match: finds the meeting an import already added. */
  externalId?: string;
}

export const meetingsKeys = {
  list: (projectId: string, filter: MeetingFilter) =>
    ['projects', projectId, 'meetings', filter] as const,
  one: (key: string, includeTranscript: boolean) =>
    ['meetings', key, { includeTranscript }] as const,
};

/** GET api/projects/{projectId}/meetings. */
export const listMeetings = (projectId: string, filter: MeetingFilter = {}) => {
  const params = new URLSearchParams();
  for (const name of ['from', 'to', 'attendee', 'words', 'externalId'] as const) {
    const value = filter[name];
    if (value) params.set(name, value);
  }
  if (filter.unlinked === true) params.set('unlinked', 'true');
  const search = params.toString();
  return api.get<MeetingListDto>(
    `/api/projects/${encodeURIComponent(projectId)}/meetings${search ? `?${search}` : ''}`,
  );
};

/** POST api/projects/{projectId}/meetings. */
export const addMeeting = (projectId: string, request: AddMeetingRequest) =>
  api.post<AddMeetingResultDto>(`/api/projects/${encodeURIComponent(projectId)}/meetings`, request);

/** GET api/meetings/{key}. */
export const getMeeting = (key: string, includeTranscript = false) =>
  api.get<MeetingDto>(
    `/api/meetings/${encodeURIComponent(key)}${includeTranscript ? '?includeTranscript=true' : ''}`,
  );

/** PATCH api/meetings/{key}; a stale revision is a 409 ConflictDto. */
export const updateMeeting = (key: string, request: UpdateMeetingRequest) =>
  api.patch<MeetingDto>(`/api/meetings/${encodeURIComponent(key)}`, request);
