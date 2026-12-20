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
  // The mock-up cuts Friday's text by hand after "safe updates", with the three dots in the text itself.
  runs: nightlyRuns.runs.slice(0, 2).map((run, index) =>
    index === 0
      ? {
          ...run,
          text: '3 packages are behind. I opened pull request #482 with the two safe updates…',
        }
      : run,
  ),
  nextBefore: null,
};
