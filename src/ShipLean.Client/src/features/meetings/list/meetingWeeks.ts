// Week groups for the list, worked out from the server's label ("Mon 19 Oct, 09:10") and the year in `startedAt`: no
// Date objects (UTC everywhere), only day arithmetic. A week runs Monday to Sunday.
const WEEKDAYS = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

const isLeap = (year: number) => (year % 4 === 0 && year % 100 !== 0) || year % 400 === 0;
const daysIn = (year: number, month: number) =>
  month === 1 ? (isLeap(year) ? 29 : 28) : [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31][month];

export interface MeetingWhen {
  /** "Mon 19 Oct" */
  day: string;
  /** "09:10" */
  time: string;
  /** "19–25 Oct" */
  week: string;
}

/** Splits a server label into its day and time and names its week; null when the label is not in that shape. */
export function whenOf(startedAt: string, label: string): MeetingWhen | null {
  const match = /^(\w{3}) (\d{1,2}) (\w{3}), (\d{2}:\d{2})$/.exec(label);
  if (!match) return null;
  const weekday = WEEKDAYS.indexOf(match[1]);
  const month = MONTHS.indexOf(match[3]);
  const year = Number(startedAt.slice(0, 4));
  if (weekday < 0 || month < 0) return null;
  // Walk back to the Monday, then forward to the Sunday, rolling the month over as needed.
  let monthStart = month;
  let yearStart = year;
  let first = Number(match[2]) - weekday;
  if (first < 1) {
    monthStart = (month + 11) % 12;
    yearStart = month === 0 ? year - 1 : year;
    first += daysIn(yearStart, monthStart);
  }
  let monthEnd = monthStart;
  let last = first + 6;
  if (last > daysIn(yearStart, monthStart)) {
    last -= daysIn(yearStart, monthStart);
    monthEnd = (monthStart + 1) % 12;
  }
  const week =
    monthStart === monthEnd
      ? `${first}–${last} ${MONTHS[monthEnd]}`
      : `${first} ${MONTHS[monthStart]} – ${last} ${MONTHS[monthEnd]}`;
  return { day: `${match[1]} ${match[2]} ${match[3]}`, time: match[4], week };
}
