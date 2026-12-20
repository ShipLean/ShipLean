import type {
  RitualDto,
  RitualFormDto,
  RitualListDto,
  RitualListItemDto,
  RitualMarkDto,
  RitualPut,
  RitualRunDetailDto,
  RitualRunsDto,
  RitualSchedulePreviewDto,
} from '@shiplean/core/api/rituals';
import form from '../../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-form.json' with { type: 'json' };
import list from '../../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-list.json' with { type: 'json' };
import mark from '../../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-mark.json' with { type: 'json' };
import put from '../../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-put.json' with { type: 'json' };
import run from '../../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-run.json' with { type: 'json' };
import runs from '../../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-runs.json' with { type: 'json' };
import preview from '../../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-schedule-preview.json' with { type: 'json' };
import ritual from '../../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual.json' with { type: 'json' };

// The pinned wire shapes (src/ShipLean.TestSupport/DtoFixtures/rituals), typed. Core.Client's rituals.test.ts checks each file
// against its type, so these casts can't hide a drift.
export const ritualFixtures = {
  list: list as RitualListDto,
  mark: mark as RitualMarkDto,
  form: form as RitualFormDto,
  put: put as RitualPut,
  ritual: ritual as RitualDto,
  runs: runs as RitualRunsDto,
  run: run as RitualRunDetailDto,
  preview: preview as RitualSchedulePreviewDto,
};

/** A ritual name longer than 80 characters, to check a row, a heading and a phone screen wrap it. */
export const LONG_RITUAL_NAME =
  'Weekly check that every public page, help article and release note links only to pages that still exist';

/** One prompt line of 400 characters with no break, to check a prompt box wraps it. */
export const LONG_PROMPT_LINE =
  'Check every package against the advisory feed and report each one that is behind. '
    .repeat(6)
    .slice(0, 400);

/** The list's rows plus one whose name is {@link LONG_RITUAL_NAME}. */
export const longNameRitualRow: RitualListItemDto = {
  ...ritualFixtures.list.rituals[1],
  id: '0193e000-0000-7000-8000-000000000004',
  name: LONG_RITUAL_NAME,
};

export const listWithLongName: RitualListDto = {
  ...ritualFixtures.list,
  rituals: [...ritualFixtures.list.rituals, longNameRitualRow],
};

/** The ritual with the long name and a 400-character prompt line. */
export const longRitual: RitualDto = {
  ...ritualFixtures.ritual,
  id: longNameRitualRow.id,
  name: LONG_RITUAL_NAME,
  prompt: `${LONG_PROMPT_LINE}\nThen open one work item for each broken link.`,
};

const formRitual = ritualFixtures.form.ritual;
if (formRitual === null) throw new Error('ritual-form.json holds a ritual');

/** The form for {@link longRitual}. */
export const longRitualForm: RitualFormDto = {
  ...ritualFixtures.form,
  ritual: { ...formRitual, id: longRitual.id, name: LONG_RITUAL_NAME, prompt: longRitual.prompt },
};

/** One paragraph of 2,000 characters with no line break, to check a run's text is cut after two lines. */
export const LONG_RUN_TEXT = Array.from(
  { length: 286 },
  (_, index) => `word${String(index).padStart(3, '0')}`,
)
  .join(' ')
  .slice(0, 2000);

/** The list with a 2,000-character text in the last run of its second ritual. */
export const listWithLongRunText: RitualListDto = {
  ...ritualFixtures.list,
  rituals: ritualFixtures.list.rituals.map((ritual, index) =>
    index === 1 && ritual.lastRun !== null
      ? { ...ritual, lastRun: { ...ritual.lastRun, text: LONG_RUN_TEXT } }
      : ritual,
  ),
};
