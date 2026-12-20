import type { RitualListDto, RitualRunsDto } from '@shiplean/core/api/rituals';
import { nightlyRuns, ritualsList } from './rituals';

// The sample data of the phone mock-ups (design/screens/rituals-phone.*.png, ritual-phone.*.png): the first three rituals of the
// desktop list and the one with the long name, and Nightly dependency check's two newest runs.

const [broken, nightly, tidy, , docs] = ritualsList.rituals;

/** rituals-phone: four rows, the last on the long name. */
export const ritualsPhoneList: RitualListDto = {
  ...ritualsList,
  rituals: [broken, nightly, tidy, docs],
};

/** ritual-phone: the runs list holds two runs, Friday's open under its row. */
export const nightlyPhoneRuns: RitualRunsDto = {
  runs: nightlyRuns.runs.slice(0, 2),
  nextBefore: null,
};
