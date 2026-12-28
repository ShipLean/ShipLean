import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type {
  RitualDto,
  RitualFormDto,
  RitualSchedule,
  RitualSchedulePreviewDto,
} from '@shiplean/core/api/rituals';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { UNSAVED_MESSAGE } from '../../workItem/form/useUnsavedGuard';
import { stubRituals, type RitualReads, type RitualWrites } from '../ct/stubRituals';
import { LONG_RITUAL_NAME, ritualFixtures } from '../fixtures';
import { ritualsTestIds as ids } from '../testIds';
import { harnessIds } from './ct/harnessIds';
import { RitualFormHarness } from './ct/RitualFormHarness';
import { ritualStarters } from './ritualStarters';

// The new and edit form at 1280 px (design/screens/ritual-form.light.png). SchedulePicker is the real one: a spec reads the zone
// and the error through the picker's test ids and changes the schedule through its controls. The phone is RitualForm.phone.spec.tsx.
const fixtures = ritualFixtures;
const savedRitual = fixtures.form.ritual!;
const me = '0193e000-0000-7000-8000-000000000301';
const base = '/api/projects/p1/rituals';

const mount = async (
  page: Page,
  options: { reads?: RitualReads; writes?: RitualWrites; me?: string } = {},
) => {
  await stubShell(page, options.me === undefined ? {} : { me: { id: options.me } });
  const stubbed = await stubRituals(page, options.reads, options.writes);
  // A new ritual's form read has no id and no ritual (C4).
  await page.route(`**${base}/form`, (route) =>
    route.fulfill({ json: { ...(options.reads?.form ?? fixtures.form), ritual: null } }),
  );
  return stubbed;
};

const formWith = (ritual: Partial<NonNullable<RitualFormDto['ritual']>>): RitualFormDto => ({
  ...fixtures.form,
  ritual: { ...savedRitual, ...ritual },
});

const refusal = (code: string, error: string, field?: string) => ({
  status: code === 'forbidden' ? 403 : 400,
  json: { code, error, ...(field === undefined ? {} : { field }) },
});

const sizes = (page: Page) =>
  page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));

test('RitualForm_WhenNew_ShouldStartEmptyWithSaveOffAndSaveAndTurnOnAfterTyping', async ({
  mount: mountComponent,
  page,
}) => {
  const { requests } = await mount(page);
  await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });

  await expect(page.getByTestId(ids.pageTitle)).toHaveText('New ritual');
  await expect(page.getByTestId(ids.formName)).toHaveValue('');
  await expect(page.getByTestId(ids.formPrompt)).toHaveValue('');
  await expect(page.getByTestId(ids.scheduleZone)).toHaveText('Bangkok');
  await expect(page.getByTestId(ids.formSave)).toHaveText('Save and turn on');
  await expect(page.getByTestId(ids.formSave)).toBeDisabled();
  await expect(page.getByTestId(ids.formConnection)).toHaveValue('');
  await expect(page.getByTestId(ids.formConnection)).toContainText('Project default (agent-relay)');

  await page.getByTestId(ids.formName).fill('Weekly changelog');
  await expect(page.getByTestId(ids.formSave)).toBeDisabled();
  await page.getByTestId(ids.formPrompt).fill('Write the changelog.');
  await expect(page.getByTestId(ids.formSave)).toBeEnabled();
  await page.getByTestId(ids.formSave).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${fixtures.ritual.id}`,
  );
  const post = requests.find((r) => r.method === 'POST' && r.url === base)!;
  expect(post.body).toEqual({
    name: 'Weekly changelog',
    prompt: 'Write the changelog.',
    schedule: {
      kind: 'everyDay',
      time: '09:00',
      days: null,
      dayOfMonth: null,
      everyHours: null,
      cron: null,
    },
    connectionId: null,
    enabled: true,
  });
});

test('RitualForm_WhenNewWithAConnectionChosen_ShouldSendItsId', async ({
  mount: mountComponent,
  page,
}) => {
  const { requests } = await mount(page);
  await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });

  await page.getByTestId(ids.formName).fill('A');
  await page.getByTestId(ids.formPrompt).fill('B');
  await page.getByTestId(ids.formConnection).selectOption(fixtures.form.connections[1].id);
  await page.getByTestId(ids.formSave).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText(/rituals\/0193/);
  const post = requests.find((r) => r.method === 'POST' && r.url === base)!;
  expect((post.body as { connectionId: string }).connectionId).toBe(
    fixtures.form.connections[1].id,
  );
});

for (const [id, starter] of Object.entries(ritualStarters)) {
  test(`RitualForm_WhenStarter_${id}_ShouldFillNameScheduleAndPromptAndSaveThem`, async ({
    mount: mountComponent,
    page,
  }) => {
    const { requests } = await mount(page);
    await mountComponent(<RitualFormHarness starter={id as keyof typeof ritualStarters} />, {
      hooksConfig: { route: `/p/SHIP/rituals/new?starter=${id}` },
    });

    await expect(page.getByTestId(ids.formName)).toHaveValue(starter.name);
    await expect(page.getByTestId(ids.formPrompt)).toHaveValue(starter.prompt);
    await expect(page.getByTestId(ids.schedulePicker)).toHaveAttribute('data-kind', 'daysOfWeek');
    await page.getByTestId(ids.formSave).click();

    await expect(page.getByTestId(harnessIds.location)).toHaveText(/rituals\/0193/);
    const post = requests.find((r) => r.method === 'POST' && r.url === base)!;
    expect(post.body).toMatchObject({
      name: starter.name,
      prompt: starter.prompt,
      schedule: starter.schedule,
    });
  });
}

test('RitualForm_WhenStarterIsUntouched_ShouldLetTheUserLeaveWithoutAsking', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualFormHarness starter="backlogTidy" />, {
    hooksConfig: { route: '/p/SHIP/rituals/new?starter=backlogTidy' },
  });
  await expect(page.getByTestId(ids.formName)).toHaveValue('Backlog tidy');

  await page.getByTestId(harnessIds.leave).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText('/elsewhere');
});

test('RitualForm_WhenEditing_ShouldLoadTheRitualAndSaveWithTheSwitchAsItWas', async ({
  mount: mountComponent,
  page,
}) => {
  const { requests } = await mount(page, { me });
  await mountComponent(<RitualFormHarness ritualId={savedRitual.id} />, {
    hooksConfig: { route: `/p/SHIP/rituals/${savedRitual.id}/edit` },
  });

  await expect(page.getByTestId(ids.pageTitle)).toHaveText('Edit ritual');
  await expect(page.getByTestId(ids.formName)).toHaveValue(savedRitual.name);
  await expect(page.getByTestId(ids.formPrompt)).toHaveValue(savedRitual.prompt);
  await expect(page.getByTestId(ids.schedulePicker)).toHaveAttribute('data-kind', 'daysOfWeek');
  await expect(page.getByTestId(ids.formSave)).toHaveText('Save');
  await expect(page.getByTestId(ids.formSave)).toBeEnabled();
  expect(requests.map((r) => `${r.method} ${r.url}`)).toContain(
    `GET ${base}/form?ritualId=${savedRitual.id}`,
  );

  await page.getByTestId(ids.formSave).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${savedRitual.id}`,
  );
  const put = requests.find((r) => r.method === 'PUT')!;
  expect(put.url).toBe(`${base}/${savedRitual.id}`);
  expect(put.body).toEqual(fixtures.put);
});

test('RitualForm_WhenEditingARitualThatIsOff_ShouldKeepItOff', async ({
  mount: mountComponent,
  page,
}) => {
  const { requests } = await mount(page, {
    me,
    reads: { form: formWith({ enabled: false }) },
  });
  await mountComponent(<RitualFormHarness ritualId={savedRitual.id} />, {
    hooksConfig: { route: `/p/SHIP/rituals/${savedRitual.id}/edit` },
  });

  await page.getByTestId(ids.formName).fill('Renamed');
  await page.getByTestId(ids.formSave).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${savedRitual.id}`,
  );
  expect(requests.find((r) => r.method === 'PUT')!.body).toMatchObject({
    name: 'Renamed',
    enabled: false,
  });
});

test('RitualForm_WhenTheRitualUsesAConnection_ShouldSelectIt', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, {
    reads: { form: formWith({ connectionId: fixtures.form.connections[1].id }) },
  });
  await mountComponent(<RitualFormHarness ritualId={savedRitual.id} />, {
    hooksConfig: { route: `/p/SHIP/rituals/${savedRitual.id}/edit` },
  });

  await expect(page.getByTestId(ids.formConnection)).toHaveValue(fixtures.form.connections[1].id);
});

test('RitualForm_WhenThePreviewIsGood_ShouldShowTheTextTheCronAndTheNextFiveRuns', async ({
  mount: mountComponent,
  page,
}) => {
  const { requests } = await mount(page);
  await mountComponent(<RitualFormHarness starter="dependencyCheck" />, {
    hooksConfig: { route: '/p/SHIP/rituals/new?starter=dependencyCheck' },
  });

  await expect(page.getByTestId(ids.previewText)).toHaveText('Weekdays at 02:00');
  await expect(page.getByTestId(ids.previewCron)).toHaveText('Saved as 0 19 * * 0-4 UTC');
  const rows = page.getByTestId(ids.previewNextRun);
  await expect(rows).toHaveCount(5);
  await expect(rows.first()).toContainText('Mon 21 Dec 02:00');
  await expect(rows.first()).toContainText('20 Dec 19:00 UTC');
  await expect(rows.last()).toContainText('Fri 25 Dec 02:00');
  const preview = requests.filter((r) => r.url === `${base}/schedule-preview`);
  expect(preview).toHaveLength(1);
  expect(preview[0].body).toEqual({ schedule: ritualStarters.dependencyCheck.schedule });
});

test('RitualForm_WhenThePreviewSaysTheScheduleIsWrong_ShouldShowTheErrorOnThePickerAndTurnSaveOff', async ({
  mount: mountComponent,
  page,
}) => {
  const error: RitualSchedulePreviewDto = {
    error: 'Runs must be at least 1 hour apart.',
    cron: null,
    text: null,
    nextRuns: [],
  };
  await mount(page, { reads: { preview: error } });
  await mountComponent(<RitualFormHarness starter="dependencyCheck" />, {
    hooksConfig: { route: '/p/SHIP/rituals/new?starter=dependencyCheck' },
  });

  await expect(page.getByTestId(ids.scheduleError)).toHaveText(
    'Runs must be at least 1 hour apart.',
  );
  await expect(page.getByTestId(ids.formSave)).toBeDisabled();
  await expect(page.getByTestId(ids.previewNextRun)).toHaveCount(0);
  await expect(page.getByTestId(ids.previewCron)).toHaveCount(0);
});

test('RitualForm_WhenThePreviewRequestFails_ShouldShowRetryAndKeepSaveOn', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let asked = 0;
  await page.route(`**${base}/schedule-preview`, (route) => {
    asked += 1;
    return asked === 1 ? route.fulfill({ status: 500, json: {} }) : route.fallback();
  });
  await mountComponent(<RitualFormHarness starter="dependencyCheck" />, {
    hooksConfig: { route: '/p/SHIP/rituals/new?starter=dependencyCheck' },
  });

  await expect(page.getByTestId(ids.previewError)).toBeVisible();
  await expect(page.getByTestId(ids.formSave)).toBeEnabled();
  await page.getByTestId(ids.previewRetry).click();

  await expect(page.getByTestId(ids.previewText)).toHaveText('Weekdays at 02:00');
  await expect(page.getByTestId(ids.previewError)).toHaveCount(0);
});

test('RitualForm_WhenTheFormRequestFails_ShouldShowAnErrorWithRetry', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let asked = 0;
  await page.route(`**${base}/form**`, (route) => {
    asked += 1;
    return asked === 1 ? route.fulfill({ status: 500, json: {} }) : route.fallback();
  });
  await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });

  await expect(page.getByTestId(ids.formError)).toBeVisible();
  await expect(page.getByTestId(ids.formName)).toHaveCount(0);
  await page.getByTestId(ids.formRetry).click();

  await expect(page.getByTestId(ids.formName)).toBeVisible();
  await expect(page.getByTestId(ids.formError)).toHaveCount(0);
});

test('RitualForm_WhenTheFormIsLoading_ShouldShowTheLoadingState', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  let release = () => {};
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route(`**${base}/form**`, async (route) => {
    await gate;
    return route.fallback();
  });
  await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });

  await expect(page.getByTestId(ids.formLoading)).toBeVisible();
  await expect(page.getByTestId(ids.pageTitle)).toHaveText('New ritual');
  release();
  await expect(page.getByTestId(ids.formName)).toBeVisible();
  await expect(page.getByTestId(ids.formLoading)).toHaveCount(0);
});

test('RitualForm_WhenAMemberOpensIt_ShouldSayOnlyAdminsCanChangeRituals', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await page.route(`**${base}/form**`, (route) =>
    route.fulfill(refusal('forbidden', 'Only project admins can do this.')),
  );
  await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });

  await expect(page.getByTestId(ids.formError)).toContainText(
    'Only project admins can change rituals.',
  );
  await expect(page.getByTestId(ids.formRetry)).toHaveCount(0);
  await expect(page.getByTestId(ids.formName)).toHaveCount(0);
  await expect(page.getByTestId(ids.formSave)).toHaveCount(0);
});

const fieldErrors = [
  ['name', ids.formName, 'A ritual with this name exists.'],
  ['prompt', ids.formPrompt, 'The prompt is too long.'],
  ['connectionId', ids.formConnection, 'That connection was removed.'],
] as const;

for (const [field, input, message] of fieldErrors) {
  test(`RitualForm_WhenTheServerRefusesField_${field}_ShouldShowItBesideTheFieldAndKeepWhatWasTyped`, async ({
    mount: mountComponent,
    page,
  }) => {
    await mount(page, { writes: { create: refusal('validation', message, field) } });
    await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });
    await page.getByTestId(ids.formName).fill('Typed name');
    await page.getByTestId(ids.formPrompt).fill('Typed prompt');

    await page.getByTestId(ids.formSave).click();

    const error = page.getByTestId(ids.fieldError);
    await expect(error).toHaveCount(1);
    await expect(error).toHaveText(message);
    await expect(page.getByTestId(input)).toBeVisible();
    await expect(page.getByTestId(ids.formSaveError)).toHaveCount(0);
    await expect(page.getByTestId(ids.formName)).toHaveValue('Typed name');
    await expect(page.getByTestId(ids.formPrompt)).toHaveValue('Typed prompt');
    await expect(page.getByTestId(harnessIds.location)).toHaveText('/p/SHIP/rituals/new');
    await expect(page.getByTestId(ids.formSave)).toBeEnabled();
  });
}

test('RitualForm_WhenTheServerRefusesTheSchedule_ShouldShowItOnThePickerAndKeepWhatWasTyped', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, {
    writes: { create: refusal('validation', 'The cron has 4 fields.', 'schedule') },
  });
  await mountComponent(<RitualFormHarness starter="backlogTidy" />, {
    hooksConfig: { route: '/p/SHIP/rituals/new?starter=backlogTidy' },
  });

  await page.getByTestId(ids.formSave).click();

  await expect(page.getByTestId(ids.scheduleError)).toHaveText('The cron has 4 fields.');
  await expect(page.getByTestId(ids.formName)).toHaveValue('Backlog tidy');
  await expect(page.getByTestId(ids.formSaveError)).toHaveCount(0);
});

test('RitualForm_WhenTheServerRefusesWithoutAField_ShouldShowAMessageAboveTheFormAndKeepWhatWasTyped', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, {
    writes: { create: refusal('blocked', 'Rituals needs a live agent connection.') },
  });
  await mountComponent(<RitualFormHarness starter="backlogTidy" />, {
    hooksConfig: { route: '/p/SHIP/rituals/new?starter=backlogTidy' },
  });

  await page.getByTestId(ids.formSave).click();

  await expect(page.getByTestId(ids.formSaveError)).toHaveText(
    'Rituals needs a live agent connection.',
  );
  await expect(page.getByTestId(ids.fieldError)).toHaveCount(0);
  await expect(page.getByTestId(ids.formName)).toHaveValue('Backlog tidy');
});

test('RitualForm_WhenThereAreUnsavedChanges_ShouldStayAndSayWhyOnLeaving', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });
  await page.getByTestId(ids.formName).fill('Half written');

  await page.getByTestId(harnessIds.leave).click();

  await expect(page.getByTestId('toast')).toContainText(UNSAVED_MESSAGE);
  await expect(page.getByTestId(harnessIds.location)).toHaveText('/p/SHIP/rituals/new');
  await expect(page.getByTestId(ids.formName)).toHaveValue('Half written');
});

test('RitualForm_WhenCancelIsPressedWithChanges_ShouldGoBackToTheListWithoutAsking', async ({
  mount: mountComponent,
  page,
}) => {
  const { requests } = await mount(page);
  await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });
  await page.getByTestId(ids.formName).fill('Half written');

  await page.getByTestId(ids.formCancel).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText('/p/SHIP/rituals');
  expect(requests.some((r) => r.method === 'POST' && r.url === base)).toBe(false);
});

test('RitualForm_WhenCancelIsPressedOnAnEdit_ShouldGoBackToTheRitual', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page);
  await mountComponent(<RitualFormHarness ritualId={savedRitual.id} />, {
    hooksConfig: { route: `/p/SHIP/rituals/${savedRitual.id}/edit` },
  });
  await expect(page.getByTestId(ids.formName)).toHaveValue(savedRitual.name);

  await page.getByTestId(ids.formCancel).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${savedRitual.id}`,
  );
});

test('RitualForm_WhenNew_ShouldSayTheRitualRunsAsYou', async ({ mount: mountComponent, page }) => {
  await mount(page);
  await mountComponent(<RitualFormHarness />, { hooksConfig: { route: '/p/SHIP/rituals/new' } });

  await expect(page.getByTestId(ids.railRunsAs)).toContainText('You');
  await expect(page.getByTestId(ids.railRunsAs)).toContainText(
    'Runs start in your name, and stop if you leave the project. If the agent can change ShipLean, its changes show as the account it is signed in with.',
  );
});

test('RitualForm_WhenEditingYourOwnRitual_ShouldNotWarnAboutRunningAsYou', async ({
  mount: mountComponent,
  page,
}) => {
  await mount(page, { me });
  await mountComponent(<RitualFormHarness ritualId={savedRitual.id} />, {
    hooksConfig: { route: `/p/SHIP/rituals/${savedRitual.id}/edit` },
  });

  await expect(page.getByTestId(ids.railRunsAs)).toContainText('You');
  await expect(page.getByTestId(ids.railRunsAs)).not.toContainText('Saving makes');
});

test('RitualForm_WhenEditingARitualThatRunsAsSomeoneElse_ShouldSaySavingMakesItRunAsYou', async ({
  mount: mountComponent,
  page,
}) => {
  const other: RitualDto = {
    ...fixtures.ritual,
    runsAs: { ...fixtures.ritual.runsAs, id: 'someone-else', name: 'Tom Okafor' },
  };
  await mount(page, { me, reads: { ritual: other } });
  await mountComponent(<RitualFormHarness ritualId={savedRitual.id} />, {
    hooksConfig: { route: `/p/SHIP/rituals/${savedRitual.id}/edit` },
  });

  await expect(page.getByTestId(ids.railRunsAs)).toContainText(
    'Saving makes this ritual run as you.',
  );
  await expect(page.getByTestId(ids.railRunsAs)).toContainText('It now runs as Tom Okafor.');
});

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualForm_At1280px_ShouldFillTheWidthWithTheRailBesideTheFormAndNothingScrollsSideways_${scheme}`, async ({
    mount: mountComponent,
    page,
  }) => {
    await page.setViewportSize({ width: 1280, height: 900 });
    await page.emulateMedia({ colorScheme: scheme });
    await mount(page, {
      me,
      reads: { form: formWith({ name: LONG_RITUAL_NAME }) },
    });
    await mountComponent(<RitualFormHarness ritualId={savedRitual.id} />, {
      hooksConfig: { route: `/p/SHIP/rituals/${savedRitual.id}/edit` },
    });
    await expect(page.getByTestId(ids.previewNextRun)).toHaveCount(5);

    // A mount is 248px narrower than the window (docs/testing.md, "Component mounts").
    const width = 1280 - 248;
    const header = (await page.locator('header').boundingBox())!;
    expect(header.x).toBe(0);
    expect(header.width).toBe(width);
    const rail = (await page.getByTestId(ids.railSchedule).boundingBox())!;
    const name = (await page.getByTestId(ids.formName).boundingBox())!;
    expect(rail.x).toBeGreaterThan(name.x + name.width);
    expect(rail.x + rail.width).toBeLessThanOrEqual(width);
    const sent = await sizes(page);
    expect(sent.scroll).toBeLessThanOrEqual(sent.client);
    await page.screenshot({
      path: `${process.env.RITUAL_SHOTS ?? 'test-results'}/ritual-form-${scheme}.png`,
    });
  });
}

// The schedule preview with the real picker (SHIP-2791). The page clock is paused and moved by hand, and the answers to the
// preview are held until the spec gives them, so the delay and the order of the answers are the spec's.
interface HeldPreview {
  schedule: RitualSchedule;
  answer: (json: RitualSchedulePreviewDto) => Promise<void>;
}

const holdPreviews = async (page: Page) => {
  const held: HeldPreview[] = [];
  await page.route(`**${base}/schedule-preview`, (route) => {
    const { schedule } = route.request().postDataJSON() as { schedule: RitualSchedule };
    held.push({ schedule, answer: (json) => route.fulfill({ json }) });
  });
  return held;
};

const pauseClock = async (page: Page) => {
  await page.clock.install({ time: 0 });
  await page.clock.pauseAt(1000);
};

const good = (text: string): RitualSchedulePreviewDto => ({ ...fixtures.preview, text });
const wrong = (error: string): RitualSchedulePreviewDto => ({
  error,
  cron: null,
  text: null,
  nextRuns: [],
});

// A round trip to the page: what the page was going to send has been sent by now.
const settle = (page: Page) => page.getByTestId(ids.scheduleKind).inputValue();

const openDependencyCheck = async (
  page: Page,
  mountComponent: Parameters<Parameters<typeof test>[2]>[0]['mount'],
) => {
  await pauseClock(page);
  await mount(page);
  const held = await holdPreviews(page);
  await mountComponent(<RitualFormHarness starter="dependencyCheck" />, {
    hooksConfig: { route: '/p/SHIP/rituals/new?starter=dependencyCheck' },
  });
  // The form loads through query timers, which only move when the spec moves the clock.
  await expect
    .poll(async () => {
      await page.clock.runFor(1);
      return page.getByTestId(ids.formName).count();
    })
    .toBe(1);
  await page.clock.runFor(300);
  await expect.poll(() => held.length).toBe(1);
  await held[0].answer(good('Weekdays at 02:00'));
  await expect(page.getByTestId(ids.previewText)).toHaveText('Weekdays at 02:00');
  return held;
};

test('RitualForm_WhenTheScheduleChanges_ShouldAskTheServerOnceThreeHundredMillisecondsAfterTheLastChange', async ({
  mount: mountComponent,
  page,
}) => {
  const held = await openDependencyCheck(page, mountComponent);

  await page.getByTestId(ids.scheduleKind).selectOption('everyHours');
  await page.clock.runFor(200);
  await page.getByTestId(ids.scheduleEveryHours).selectOption('2');
  await page.clock.runFor(299);
  await settle(page);
  expect(held).toHaveLength(1);

  await page.clock.runFor(1);
  await expect.poll(() => held.length).toBe(2);
  expect(held[1].schedule).toEqual({
    kind: 'everyHours',
    time: '02:00',
    days: null,
    dayOfMonth: null,
    everyHours: 2,
    cron: null,
  });
  await page.clock.runFor(5000);
  await settle(page);
  expect(held).toHaveLength(2);
});

test('RitualForm_WhenAnAnswerForAnEarlierScheduleComesBackLate_ShouldIgnoreIt', async ({
  mount: mountComponent,
  page,
}) => {
  const held = await openDependencyCheck(page, mountComponent);

  await page.getByTestId(ids.scheduleKind).selectOption('everyHours');
  await page.clock.runFor(300);
  await expect.poll(() => held.length).toBe(2);
  await page.getByTestId(ids.scheduleEveryHours).selectOption('2');
  await page.clock.runFor(300);
  await expect.poll(() => held.length).toBe(3);

  await held[2].answer(good('Every 2 hours, starting at 02:00'));
  await expect(page.getByTestId(ids.previewText)).toHaveText('Every 2 hours, starting at 02:00');
  await held[1].answer(wrong('An old answer that must not show.'));
  await page.clock.runFor(1);
  await settle(page);

  await expect(page.getByTestId(ids.scheduleError)).toHaveCount(0);
  await expect(page.getByTestId(ids.previewText)).toHaveText('Every 2 hours, starting at 02:00');
  await expect(page.getByTestId(ids.formSave)).toBeEnabled();
});

test('RitualForm_WhenTheServerSaysTheChangedScheduleIsWrong_ShouldShowItAtThePickerTurnSaveOffAndClearItAfterTheNextGoodAnswer', async ({
  mount: mountComponent,
  page,
}) => {
  const held = await openDependencyCheck(page, mountComponent);
  await expect(page.getByTestId(ids.formSave)).toBeEnabled();

  await page.getByTestId(ids.scheduleKind).selectOption('everyHours');
  await page.clock.runFor(300);
  await expect.poll(() => held.length).toBe(2);
  await held[1].answer(wrong('Runs must be at least 1 hour apart.'));
  await expect(page.getByTestId(ids.scheduleError)).toHaveText(
    'Runs must be at least 1 hour apart.',
  );
  await expect(page.getByTestId(ids.formSave)).toBeDisabled();

  await page.getByTestId(ids.scheduleEveryHours).selectOption('2');
  await page.clock.runFor(300);
  await expect.poll(() => held.length).toBe(3);
  await held[2].answer(good('Every 2 hours, starting at 02:00'));
  await expect(page.getByTestId(ids.scheduleError)).toHaveCount(0);
  await expect(page.getByTestId(ids.formSave)).toBeEnabled();
});

test('RitualForm_WhenACustomRitualChangesToEveryDay_ShouldSaveTimeNineOClock', async ({
  mount: mountComponent,
  page,
}) => {
  const customSchedule: RitualSchedule = {
    kind: 'custom',
    time: null,
    days: null,
    dayOfMonth: null,
    everyHours: null,
    cron: '0 19 * * 0-4',
  };
  const { requests } = await mount(page, {
    me,
    reads: { form: formWith({ schedule: customSchedule }) },
  });
  await mountComponent(<RitualFormHarness ritualId={savedRitual.id} />, {
    hooksConfig: { route: `/p/SHIP/rituals/${savedRitual.id}/edit` },
  });
  await expect(page.getByTestId(ids.scheduleCron)).toHaveValue('0 19 * * 0-4');

  await page.getByTestId(ids.scheduleKind).selectOption('everyDay');
  await expect(page.getByTestId(ids.scheduleTime)).toHaveValue('09:00');
  await page.getByTestId(ids.formSave).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText(
    `/p/SHIP/rituals/${savedRitual.id}`,
  );
  const put = requests.find((r) => r.method === 'PUT')!;
  expect((put.body as { schedule: RitualSchedule }).schedule).toEqual({
    kind: 'everyDay',
    time: '09:00',
    days: null,
    dayOfMonth: null,
    everyHours: null,
    cron: null,
  });
});
