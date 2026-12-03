import type {
  MeetingAttendeeDto,
  MeetingDto,
  MeetingListDto,
  MeetingListItemDto,
  MeetingSource,
} from '@shiplean/core/api/meetings';
import { PEOPLE } from '../../../pages/screenshots/shellStub';

// The design's sample meetings (design/screens/meetings-data.js), for the screenshot tests that set the built screens
// beside the mock-ups: SHIP-183 to SHIP-164, and SHIP-181 as the full record.
type Person = keyof typeof PEOPLE;
const member = (position: number, who: Person): MeetingAttendeeDto => ({
  position,
  name: PEOPLE[who].name,
  memberId: PEOPLE[who].id,
  memberName: PEOPLE[who].name,
});
const text = (position: number, name: string): MeetingAttendeeDto => ({
  position,
  name,
  memberId: null,
  memberName: null,
});
const members = (...who: Person[]) => who.map((w, i) => member(i + 1, w));

const THIS_WEEK = 'This week · 19–25 Oct';
const item = (
  key: string,
  title: string,
  startedAtLabel: string,
  weekLabel: string,
  summaryLine: string,
  durationMinutes: number,
  source: MeetingSource,
  attendees: MeetingAttendeeDto[],
  linkCount: number,
  attachmentCount: number,
): MeetingListItemDto => ({
  key,
  title,
  startedAt: '2026-10-21T14:00:00+00:00',
  startedAtLabel,
  weekLabel,
  summaryLine,
  durationMinutes,
  source,
  externalId: null,
  attendees,
  linkCount,
  attachmentCount,
});

export const shotList: MeetingListDto = {
  total: 6,
  textAttendees: [
    'Alex',
    'Jordan (UX research)',
    'Matt (Contoso)',
    'Rosa Delgado',
    'Speaker 3',
    'Speaker 4',
    'T. Okafor',
  ],
  items: [
    item(
      'SHIP-183',
      'Vault rate limit: follow-up with payments',
      'Fri 23 Oct, 15:00',
      THIS_WEEK,
      'Payments will raise the per-merchant limit from 40 to 120 requests a second on staging by Wednesday. Matt asked for a load-test window before it goes to production.',
      30,
      'other',
      [member(1, 'priya'), text(2, 'T. Okafor'), text(3, 'Matt (Contoso)'), text(4, 'Speaker 4')],
      0,
      0,
    ),
    item(
      'SHIP-182',
      'Sprint 24 mid-sprint check',
      'Thu 22 Oct, 10:00',
      THIS_WEEK,
      'Passkey sign-in is behind on Android. Address autocomplete is on track. Ana moved the biometric crash into Sprint 25.',
      25,
      'plaud',
      members('priya', 'mei', 'sam', 'ana'),
      3,
      1,
    ),
    item(
      'SHIP-181',
      'Checkout v2 design review',
      'Wed 21 Oct, 14:00',
      THIS_WEEK,
      'Radio rows over cards for the saved card picker. Expired cards stay visible but greyed out. Gift card balance moves to after Review.',
      55,
      'other',
      [...members('priya', 'mei', 'tom', 'sam'), text(5, 'Jordan (UX research)')],
      4,
      3,
    ),
    item(
      'SHIP-180',
      'Passkey crash triage',
      'Mon 19 Oct, 11:30',
      THIS_WEEK,
      'iOS treats a cancelled Face ID prompt as fatal. Same handling as SHIP-118. Sam to fix in Sprint 25.',
      20,
      'other',
      [member(1, 'sam'), member(2, 'ana'), text(3, 'Alex')],
      2,
      0,
    ),
    item(
      'SHIP-168',
      'Sprint 24 planning',
      'Mon 12 Oct, 09:30',
      '12–18 Oct',
      'Committed 21 points. Checkout v2 first, passkey sign-in second.',
      60,
      'other',
      members('priya', 'tom', 'mei', 'sam', 'ana'),
      7,
      2,
    ),
    item(
      'SHIP-164',
      'Reporting kickoff with two merchants',
      'Thu 8 Oct, 16:00',
      '5–11 Oct',
      'Both merchants want CSV export before dashboards. Weekly digest is a nice-to-have.',
      45,
      'other',
      [member(1, 'ana'), text(2, 'Rosa Delgado'), text(3, 'Speaker 3')],
      0,
      1,
    ),
  ],
};

const TRANSCRIPT = [
  "[00:00:04] Priya Shah: Okay, we're recording. This is the Checkout v2 design review. Mei, do you want to start with the picker?",
  "[00:00:12] Mei Lin: Sure. Two options in the deck: cards in a grid, or radio rows. I'm leaning rows.",
  '[00:00:31] Jordan (UX research): The sessions back that up. Five of eight people with more than three saved cards scrolled past the grid without seeing the fourth card.',
  '[00:01:02] Tom Okafor: Rows are also easier for us. The vault only gives brand, last four and expiry.',
  '[00:01:20] Priya Shah: Rows, then. What about expired cards?',
  '[00:01:26] Mei Lin: Shown, greyed out, with "Expired 08/26". You can see it, so people don\'t think the card was deleted.',
].join('\n');

// SHIP-181 as the meeting page reads it: the transcript left out, its size and opening in its place.
export const shotMeeting: MeetingDto = {
  key: 'SHIP-2400',
  title: 'Checkout v2 design review',
  startedAt: '2026-10-21T14:00:00+00:00',
  startedAtLabel: 'Wed 21 Oct, 14:00',
  startedDayLabel: 'Wed 21 Oct 2026',
  timeRangeLabel: '14:00–14:55',
  startedDate: '2026-10-21',
  startedTime: '14:00',
  durationMinutes: 55,
  source: 'plaud',
  externalId: null,
  externalUrl: null,
  summary:
    '**Decided**\n\n- Saved card picker uses **radio rows**, not cards\n- Expired cards stay visible, greyed out\n\n**Follow-ups**\n\n- Tom sets up a call with payments',
  transcript: null,
  hasTranscript: true,
  transcriptEditedAt: null,
  transcriptEditedAtLabel: null,
  transcriptEditedBy: null,
  addedByName: 'Claude Code (claude.ai)',
  addedVia: 'add_meeting',
  addedAtLabel: 'Wed 21 Oct, 15:10',
  attendees: [...members('priya', 'mei', 'tom', 'sam'), text(5, 'Jordan (UX research)')],
  linkCount: 1,
  attachmentCount: 1,
  revision: 3,
  openUrl: '/p/SHIP/meetings/SHIP-2400',
  transcriptLineCount: 16,
  transcriptWordCount: 273,
  transcriptPreview: TRANSCRIPT.slice(0, 100),
};

// The same meeting with its transcript, for the open view.
export const shotMeetingWithTranscript: MeetingDto = { ...shotMeeting, transcript: TRANSCRIPT };
