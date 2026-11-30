/*
 * Sample meetings for the SHIP-2339 reference screens (meetings.html, meeting.html, feature.html, settings.html).
 * Fictional, like the rest of the design data. "Today" is Sat 24 Oct 2026. Meetings take the project's usual keys (D8).
 * attendees: a string is a project member id (people in shared.js); { text } is a name kept as transcribed (D6).
 */
(() => {
  const meetings = [
    { key: 'SHIP-183', title: 'Vault rate limit: follow-up with payments', day: 'Fri 23 Oct', time: '15:00', dur: 30, source: 'Teams',
      attendees: ['priya', { text: 'T. Okafor' }, { text: 'Matt (Contoso)' }, { text: 'Speaker 4' }], links: 0, files: 0, by: 'agent', fresh: true,
      summary: 'Payments will raise the per-merchant limit from 40 to 120 requests a second on staging by Wednesday. Matt asked for a load-test window before it goes to production.' },
    { key: 'SHIP-182', title: 'Sprint 24 mid-sprint check', day: 'Thu 22 Oct', time: '10:00', dur: 25, source: 'Plaud',
      attendees: ['priya', 'mei', 'sam', 'ana'], links: 3, files: 1, by: 'priya',
      summary: 'Passkey sign-in is behind on Android. Address autocomplete is on track. Ana moved the biometric crash into Sprint 25.' },
    { key: 'SHIP-181', title: 'Checkout v2 design review', day: 'Wed 21 Oct', time: '14:00', dur: 55, source: 'Zoom',
      attendees: ['priya', 'mei', 'tom', 'sam', { text: 'Jordan (UX research)' }], links: 4, files: 3, by: 'agent',
      summary: 'Radio rows over cards for the saved card picker. Expired cards stay visible but greyed out. Gift card balance moves to after Review.' },
    { key: 'SHIP-180', title: 'Passkey crash triage', day: 'Mon 19 Oct', time: '11:30', dur: 20, source: 'Teams',
      attendees: ['sam', 'ana', { text: 'Alex' }], links: 2, files: 0, by: 'agent',
      summary: 'iOS treats a cancelled Face ID prompt as fatal. Same handling as SHIP-118. Sam to fix in Sprint 25.' },
    { key: 'SHIP-168', title: 'Sprint 24 planning', day: 'Mon 12 Oct', time: '09:30', dur: 60, source: 'Manual',
      attendees: ['priya', 'tom', 'mei', 'sam', 'ana'], links: 7, files: 2, by: 'priya',
      summary: 'Committed 21 points. Checkout v2 first, passkey sign-in second.' },
    { key: 'SHIP-164', title: 'Reporting kickoff with two merchants', day: 'Thu 8 Oct', time: '16:00', dur: 45, source: 'Zoom',
      attendees: ['ana', { text: 'Rosa Delgado' }, { text: 'Speaker 3' }], links: 0, files: 1, by: 'agent',
      summary: 'Both merchants want CSV export before dashboards. Weekly digest is a nice-to-have.' },
  ];

  // The full record behind SHIP-181, the meeting page's default.
  const transcript = [
    ['Priya Shah', '00:00:04', 'Okay, we\'re recording. This is the Checkout v2 design review. Mei, do you want to start with the picker?'],
    ['Mei Lin', '00:00:12', 'Sure. Two options in the deck: cards in a grid, or radio rows. I\'m leaning rows.'],
    ['Jordan (UX research)', '00:00:31', 'The sessions back that up. Five of eight people with more than three saved cards scrolled past the grid without seeing the fourth card.'],
    ['Tom Okafor', '00:01:02', 'Rows are also easier for us. The vault only gives brand, last four and expiry, so there isn\'t much to put on a card anyway.'],
    ['Priya Shah', '00:01:20', 'Rows, then. What about expired cards?'],
    ['Mei Lin', '00:01:26', 'Shown, greyed out, with "Expired 08/26". You can\'t pick it, but you can see it, so people don\'t think the card was deleted.'],
    ['Sam Rivera', '00:02:10', 'One thing from support: a merchant called about this last week, Halvorsen Foods. The owner gave me his personal mobile, 07700 900 412, and said customers are confused when an expired card just vanishes.'],
    ['Priya Shah', '00:02:31', 'Good, that backs up greyed-out. We should take the number out of the transcript afterwards, though.'],
    ['Jordan (UX research)', '00:02:40', 'Do we show the default card first, or the most recent?'],
    ['Tom Okafor', '00:02:48', 'The one used last. That\'s already in the story.'],
    ['Priya Shah', '00:03:05', 'Next thing: gift card balance. Right now it\'s on the payment step.'],
    ['Mei Lin', '00:03:14', 'I\'d move it to after Review. It\'s a second input on an already busy step, and most people don\'t have one.'],
    ['Tom Okafor', '00:03:40', 'That changes SHIP-158. It\'s not started, so fine.'],
    ['Priya Shah', '00:03:52', 'And the 429s from the vault, are we blocked on load testing?'],
    ['Tom Okafor', '00:04:01', 'Yes, at about 40 requests a second. Payments are looking at it, I\'ll set up a call with them.'],
    ['Priya Shah', '00:04:20', 'Okay. So: rows, expired greyed out, gift card after Review, and Tom chases the rate limit. Thanks all.'],
  ];

  const detail = {
    'SHIP-181': {
      ended: '14:55', addedBy: 'Claude Code (agent)', addedVia: 'add_meeting', addedWhen: 'Wed 21 Oct, 15:10',
      summaryMd: '**Decided**\n\n- Saved card picker uses **radio rows**, not cards (research: 5 of 8 missed the fourth card in a grid)\n- Expired cards stay visible, greyed out, with "Expired MM/YY"; they can\'t be picked\n- The card used last is selected by default\n- Gift card balance moves from the payment step to **after Review** (changes SHIP-158)\n\n**Follow-ups**\n\n- Tom sets up a call with payments about the vault\'s 429s above 40 rps (became SHIP-183)',
      transcript,
      links: [
        { key: 'SHIP-101', type: 'feature', title: 'Checkout v2', state: 'Active' },
        { key: 'SHIP-141', type: 'story', title: 'Pay with saved card', state: 'Active' },
        { key: 'SHIP-158', type: 'story', title: 'Gift card balance check', state: 'New' },
        { key: 'SHIP-183', type: 'meeting', title: 'Vault rate limit: follow-up with payments', day: 'Fri 23 Oct' },
      ],
      urls: [{ title: 'Zoom recording', host: 'zoom.us' }],
      files: [['picker-options-v3.pdf', '2.4 MB'], ['research-sessions-oct.md', '11 KB'], ['chat-links.txt', '1 KB']],
      comments: [
        ['agent', 'Wed 21 Oct, 15:12', 'Recorded D4 and D5 on SHIP-101 from this meeting (radio rows; expired cards greyed out). Updated SHIP-158\'s description: balance check moves to after Review.'],
        ['priya', 'Thu 22 Oct, 09:02', 'Linked the follow-up call with payments (SHIP-183).'],
      ],
      history: [
        { by: 'priya', when: 'Thu 22 Oct, 09:01', what: 'Transcript edited', note: 'The old text is gone; only who and when are kept.' },
        { by: 'priya', when: 'Thu 22 Oct, 08:58', what: 'Attendee 3 · T. Okafor → Tom Okafor (member)' },
        { by: 'agent', when: 'Wed 21 Oct, 15:10', what: 'Added through add_meeting', note: '5 names: 3 matched a member, 2 kept as text' },
      ],
    },
  };
  // The just-uploaded state (SHIP-183): no links, no files, two names kept as text. Linking is post-processing (D4).
  detail['SHIP-183'] = {
    ended: '15:30', addedBy: 'Claude Code (agent)', addedVia: 'add_meeting', addedWhen: 'Fri 23 Oct, 15:41',
    summaryMd: '**Agreed**\n\n- Payments raise the per-merchant limit from **40 to 120 rps** on staging by Wednesday\n- Production change only after a load-test window (Matt to propose dates)\n\n**Open**\n\n- Whether the token cache (git.internal.example !212) removes the need for the higher limit',
    transcript: [
      ['Priya Shah', '00:00:03', 'Thanks for joining, Matt. Tom, can you give the short version?'],
      ['T. Okafor', '00:00:09', 'We get 429s from the vault at about 40 requests a second, so we can\'t load test the saved card picker.'],
      ['Matt (Contoso)', '00:00:24', 'That\'s the default per-merchant limit. We can raise it to 120 on staging this week.'],
      ['Speaker 4', '00:00:41', 'Production needs a change ticket, and we\'d want a load-test window first.'],
      ['Priya Shah', '00:00:55', 'Fine by us. Matt, could you send dates?'],
    ],
    links: [], urls: [], files: [], comments: [],
    history: [{ by: 'agent', when: 'Fri 23 Oct, 15:41', what: 'Added through add_meeting', note: '4 names: 1 matched a member, 3 kept as text' }],
  };

  window.MT = { meetings, detail };
})();
