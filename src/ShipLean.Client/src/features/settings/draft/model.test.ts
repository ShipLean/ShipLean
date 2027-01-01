import { describe, expect, it } from 'vitest';
import type { ProjectSettingsDto, StateDto } from '@shiplean/core/api/projects';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';
import {
  appNameFrom,
  changesBetween,
  parse,
  pickUnit,
  rebase,
  toDraft,
  toPut,
  validate,
} from './model';

const user = { id: 'u1', name: 'Joel', initials: 'J', avatarColour: '#5b6b8c', photoUrl: null };
const statesOf = (): StateDto[] =>
  WORK_ITEM_TYPE_IDS.flatMap((type) => [
    {
      id: `${type}-new`,
      type,
      name: 'New',
      category: 'proposed' as const,
      order: 1,
      itemCount: 0,
    },
    {
      id: `${type}-done`,
      type,
      name: 'Done',
      category: 'completed' as const,
      order: 2,
      itemCount: 2,
    },
  ]);
const saved: ProjectSettingsDto = {
  general: {
    key: 'SHIP',
    name: 'Storefront',
    description: 'd',
    workingDays: [5, 1, 2],
    agentConnectionId: null,
    repoUrl: null,
    repoBaseBranch: null,
    holidayCountry: null,
    agentConnections: [],
    bugSeverityWeights: { 1: 8, 2: 4, 3: 2, 4: 1 },
    uiSourceFolders: [],
    meetingsEnabled: false,
    sprintsEnabled: true,
    designEnabled: false,
    designReviewEnabled: false,
    ritualsEnabled: false,
    findingsEnabled: false,
    findingsAppName: null,
  },
  members: [{ user, email: 'joel@x.test', role: 'admin', status: 'active' }],
  sprints: { velocityWindow: 3, velocityOverride: null, sprintNaming: 'number' },
  states: statesOf(),
};

describe('settings draft model', () => {
  it('toDraft_WhenLoaded_ShouldSortDaysAndKeepOverrideBlank', () => {
    const draft = toDraft(saved);
    expect(draft.workingDays).toEqual([1, 2, 5]);
    expect(draft.velocityOverride).toBe('');
    expect(changesBetween(draft, draft, saved.states)).toEqual([]);
  });

  it('toDraft_WhenSavedWithoutNaming_ShouldFallBackToNumber', () => {
    const sprints = { velocityWindow: 3, velocityOverride: null };
    expect(toDraft({ ...saved, sprints }).sprintNaming).toBe('number');
  });

  it('sprintNaming_WhenChanged_ShouldBeAChangeAPutAndSurviveARebase', () => {
    const base = toDraft(saved);
    const draft = { ...base, sprintNaming: 'yearQuarterNumber' as const };
    expect(changesBetween(base, draft, saved.states)).toEqual([
      { tab: 'sprints', label: 'Sprint naming' },
    ]);
    const result = parse(draft, saved.states);
    if ('errors' in result) throw new Error('draft should parse');
    expect(toPut(draft, result.parsed, 'points').sprints.sprintNaming).toBe('yearQuarterNumber');
    const latest = { ...saved, general: { ...saved.general, name: 'Theirs' } };
    expect(rebase(latest, base, draft, saved.states).draft.sprintNaming).toBe('yearQuarterNumber');
    const theirs = {
      ...saved,
      sprints: { ...saved.sprints, sprintNaming: 'yearQuarterNumber' as const },
    };
    expect(rebase(theirs, base, base, saved.states).draft.sprintNaming).toBe('yearQuarterNumber');
  });

  it('holidayCountry_WhenPickedOrCleared_ShouldBeAChangeAndAPutOfCodeOrNull', () => {
    const base = toDraft(saved);
    expect(base.holidayCountry).toBe('');
    const draft = { ...base, holidayCountry: 'NZ' };
    expect(changesBetween(base, draft, saved.states)).toEqual([
      { tab: 'general', label: 'Public holidays' },
    ]);
    const result = parse(draft, saved.states);
    if ('errors' in result) throw new Error('draft should parse');
    expect(toPut(draft, result.parsed, 'points').general.holidayCountry).toBe('NZ');
    expect(toPut(base, result.parsed, 'points').general.holidayCountry).toBeNull();
    const latest = { ...saved, general: { ...saved.general, name: 'Theirs' } };
    expect(rebase(latest, base, draft, saved.states).draft.holidayCountry).toBe('NZ');
    const theirs = { ...saved, general: { ...saved.general, holidayCountry: 'AU' } };
    expect(rebase(theirs, base, base, saved.states).draft.holidayCountry).toBe('AU');
  });

  it('validate_WhenNothingWrong_ShouldFindNothing', () => {
    expect(validate(toDraft(saved), saved.states)).toEqual([]);
  });

  it('validate_WhenNoWorkingDayAndBlankName_ShouldNameTabAndField', () => {
    const draft = { ...toDraft(saved), name: ' ', workingDays: [] };
    expect(validate(draft, saved.states).map((e) => [e.tab, e.field])).toEqual([
      ['general', 'name'],
      ['general', 'workingDays'],
    ]);
  });

  it('validate_WhenForecastIsBad_ShouldPointAtSprints', () => {
    const draft = { ...toDraft(saved), velocityWindow: '0', velocityOverride: '1.234' };
    expect(validate(draft, saved.states).map((e) => [e.tab, e.field])).toEqual([
      ['sprints', 'velocityWindow'],
      ['sprints', 'velocityOverride'],
    ]);
  });

  it('parse_WhenSeverityWeightNotPositiveWhole_ShouldPointAtThatWeight', () => {
    const draft = {
      ...toDraft(saved),
      bugSeverityWeights: { '1': '8', '2': '0', '3': '2.5', '4': '1' },
      meetingsEnabled: false,
      designEnabled: false,
      designReviewEnabled: false,
    };

    const fields = validate(draft, saved.states).map((e) => e.field);

    expect(fields).toEqual(['bugSeverityWeight-2', 'bugSeverityWeight-3']);
  });

  it('toPut_WhenSeverityWeightsEdited_ShouldSendAllFourAsNumbers', () => {
    const draft = {
      ...toDraft(saved),
      bugSeverityWeights: { '1': '10', '2': '5', '3': '3', '4': '1' },
      meetingsEnabled: false,
      designEnabled: false,
      designReviewEnabled: false,
    };
    const result = parse(draft, saved.states);
    if (!('parsed' in result)) throw new Error('expected parsed');

    expect(toPut(draft, result.parsed, 'points').general.bugSeverityWeights).toEqual({
      '1': 10,
      '2': 5,
      '3': 3,
      '4': 1,
    });
    expect(changesBetween(toDraft(saved), draft, saved.states).map((c) => c.label)).toEqual([
      'Bug severity weights',
    ]);
  });

  it('toDraft_WhenTheServerSendsNoUiSourceFolders_ShouldHoldNone', () => {
    const general = { ...saved.general, uiSourceFolders: undefined as unknown as string[] };

    expect(toDraft({ ...saved, general }).uiSourceFolders).toBe('');
  });

  it('toDraft_WhenUiSourceFoldersSaved_ShouldShowOnePerLineAndSendThemBack', () => {
    const settings = {
      ...saved,
      general: { ...saved.general, uiSourceFolders: ['web/src', 'mobile/src'] },
    };
    const base = toDraft(settings);
    expect(base.uiSourceFolders).toBe('web/src\nmobile/src');

    const draft = { ...base, uiSourceFolders: ' \n' };
    const result = parse(draft, settings.states);
    if ('errors' in result) throw new Error('draft should parse');

    expect(toPut(draft, result.parsed, 'points').general.uiSourceFolders).toEqual([]);
    expect(changesBetween(base, draft, settings.states).map((c) => c.label)).toEqual([
      'UI source folders',
    ]);
  });

  it('toPut_WhenMemberRemovedAndOverrideSet_ShouldLeaveMemberOutAndParseOverride', () => {
    const base = toDraft(saved);
    const draft = {
      ...base,
      members: base.members.map((m) => ({ ...m, removed: true })),
      velocityOverride: '12.5',
    };
    const result = parse(draft, saved.states);
    if ('errors' in result) throw new Error('draft should parse');
    const put = toPut(draft, result.parsed, 'points');
    expect(put.members).toEqual([]);
    expect(put.sprints).toEqual({
      velocityWindow: 3,
      velocityOverride: 12.5,
      sprintNaming: 'number',
    });
  });

  it('changesBetween_WhenEveryTabEdited_ShouldListOneChangePerEdit', () => {
    const base = toDraft(saved);
    const draft = {
      ...base,
      name: 'Shop',
      members: [
        { ...base.members[0], role: 'member' as const },
        { email: 'new@x.test', user, role: 'member' as const, removed: false, fresh: true },
      ],
      velocityWindow: '4',
    };
    expect(changesBetween(base, draft, saved.states).map((c) => c.tab)).toEqual([
      'general',
      'members',
      'members',
      'sprints',
    ]);
  });

  it('changesBetween_WhenStatesStaged_ShouldListOneChangePerStateChange', () => {
    const base = toDraft(saved);
    const draft = {
      ...base,
      states: {
        add: [
          {
            id: 's1',
            type: 'story' as const,
            name: 'Review',
            category: 'inProgress' as const,
          },
        ],
        update: [],
        reorder: [{ type: 'story' as const, stateIds: ['s1'] }],
        remove: [],
      },
    };
    expect(changesBetween(base, draft, saved.states).map((c) => c.tab)).toEqual([
      'states',
      'states',
    ]);
  });

  it('rebase_WhenTeammateSaved_ShouldKeepTheirChangesAndReplayMine', () => {
    const base = toDraft(saved);
    const lee = { ...user, id: 'u2', name: 'Lee' };
    const draft = {
      ...base,
      name: 'Mine',
      members: [{ ...base.members[0], role: 'member' as const }],
    };
    const latest: ProjectSettingsDto = {
      ...saved,
      general: { ...saved.general, workingDays: [1, 2, 5, 6] },
      members: [
        ...saved.members,
        { user: lee, email: 'lee@x.test', role: 'member', status: 'active' },
      ],
    };
    const next = rebase(latest, base, draft, saved.states);
    expect(next.base).toEqual(toDraft(latest));
    expect(next.draft.name).toBe('Mine');
    expect(next.draft.workingDays).toEqual([1, 2, 5, 6]);
    expect(next.draft.members.map((m) => [m.user.id, m.role])).toEqual([
      ['u1', 'member'],
      ['u2', 'member'],
    ]);
  });

  it('toDraft_WhenDesignOn_ShouldCarryItAndToPutShouldSendIt', () => {
    const on: ProjectSettingsDto = { ...saved, general: { ...saved.general, designEnabled: true } };
    const draft = toDraft(on);
    const result = parse(draft, on.states);
    if (!('parsed' in result)) throw new Error('expected parsed');

    expect(draft.designEnabled).toBe(true);
    expect(toPut(draft, result.parsed, 'points').general.designEnabled).toBe(true);
  });

  it('changesBetween_WhenDesignToggled_ShouldListDesignOnGeneral', () => {
    const base = toDraft(saved);

    expect(changesBetween(base, { ...base, designEnabled: true }, saved.states)).toEqual([
      { tab: 'general', label: 'Design' },
    ]);
  });

  it('rebase_WhenDesignEditedLocally_ShouldKeepMyChange', () => {
    const base = toDraft(saved);
    const draft = { ...base, designEnabled: true };
    const latest: ProjectSettingsDto = {
      ...saved,
      general: { ...saved.general, workingDays: [1, 2, 5, 6] },
    };

    expect(rebase(latest, base, draft, saved.states).draft.designEnabled).toBe(true);
  });

  it('validate_WhenTypeLosesItsCompletedState_ShouldPointAtTheTypeAndBlockParse', () => {
    const base = toDraft(saved);
    const draft = {
      ...base,
      states: {
        add: [],
        update: [{ stateId: 'bug-done', name: 'Done', category: 'resolved' as const }],
        reorder: [],
        remove: [],
      },
    };
    const errors = validate(draft, saved.states);
    expect(errors).toMatchObject([{ tab: 'states', field: 'stateType-bug', type: 'bug' }]);
    expect('errors' in parse(draft, saved.states)).toBe(true);
  });

  it('validate_WhenStateNameIsBlank_ShouldPointAtTheRow', () => {
    const base = toDraft(saved);
    const draft = {
      ...base,
      states: {
        add: [],
        update: [{ stateId: 'task-new', name: ' ', category: 'proposed' as const }],
        reorder: [],
        remove: [],
      },
    };
    expect(validate(draft, saved.states)).toMatchObject([
      { tab: 'states', field: 'state-task-new', type: 'task' },
    ]);
  });

  it('changesBetween_WhenStateDeleted_ShouldSayWhatMovesWhere', () => {
    const base = toDraft(saved);
    const draft = {
      ...base,
      states: {
        add: [],
        update: [],
        reorder: [],
        remove: [{ stateId: 'bug-done', targetStateId: 'bug-new' }],
      },
    };
    expect(changesBetween(base, draft, saved.states).map((c) => c.label)).toEqual([
      'Bug: deleted Done, 2 items move to New',
    ]);
  });

  it('rebase_WhenTeammateDeletedAStateIEdited_ShouldDropMyEditsToIt', () => {
    const base = toDraft(saved);
    const draft = {
      ...base,
      states: {
        add: [],
        update: [{ stateId: 'bug-new', name: 'Triage', category: 'proposed' as const }],
        reorder: [],
        remove: [],
      },
    };
    const latest = { ...saved, states: saved.states.filter((s) => s.id !== 'bug-new') };
    expect(rebase(latest, base, draft, saved.states).draft.states.update).toEqual([]);
  });
  it('toDraft_WhenRitualsAreOn_ShouldHoldRitualsEnabled', () => {
    const on = { ...saved, general: { ...saved.general, ritualsEnabled: true } };
    expect(toDraft(on).ritualsEnabled).toBe(true);
    expect(toDraft(saved).ritualsEnabled).toBe(false);
  });

  it('changesBetween_WhenRitualsSwitched_ShouldListItOnTheRitualsTab', () => {
    const base = toDraft(saved);
    const draft = { ...base, ritualsEnabled: true };
    expect(changesBetween(base, draft, saved.states)).toEqual([
      { tab: 'rituals', label: 'Rituals' },
    ]);
    expect(changesBetween(base, base, saved.states)).toEqual([]);
  });

  it('toPut_WhenRitualsSwitched_ShouldSendRitualsEnabled', () => {
    const draft = { ...toDraft(saved), ritualsEnabled: true };
    const result = parse(draft, saved.states);
    if (!('parsed' in result)) throw new Error('expected parsed');
    expect(toPut(draft, result.parsed, 'points').general.ritualsEnabled).toBe(true);
  });

  it('rebase_WhenTeammateSwitchedRitualsAndIDidNot_ShouldTakeTheirs', () => {
    const base = toDraft(saved);
    const latest = { ...saved, general: { ...saved.general, ritualsEnabled: true } };
    expect(rebase(latest, base, base, saved.states).draft.ritualsEnabled).toBe(true);
  });

  it('rebase_WhenIEditedRituals_ShouldKeepMine', () => {
    const base = toDraft(saved);
    const draft = { ...base, ritualsEnabled: true };
    expect(rebase(saved, base, draft, saved.states).draft.ritualsEnabled).toBe(true);
  });

  const inUnit = (estimateUnit: 'points' | 'tokens'): ProjectSettingsDto => ({
    ...saved,
    sprints: { ...saved.sprints, estimateUnit },
  });
  const putOf = (base: ReturnType<typeof toDraft>, draft: ReturnType<typeof toDraft>) => {
    const result = parse(draft, saved.states);
    if ('errors' in result) throw new Error('draft should parse');
    return toPut(draft, result.parsed, base.estimateUnit).sprints;
  };

  it('toDraft_WhenLoaded_ShouldTakeTheSavedUnitAndElsePoints', () => {
    expect(toDraft(inUnit('tokens')).estimateUnit).toBe('tokens');
    expect(toDraft(saved).estimateUnit).toBe('points');
  });

  it('estimateUnit_WhenChanged_ShouldBeAChangeAndBeSent', () => {
    const base = toDraft(inUnit('points'));
    const draft = { ...base, estimateUnit: 'tokens' as const };
    expect(changesBetween(base, draft, saved.states)).toEqual([
      { tab: 'general', label: 'Estimates' },
    ]);
    expect(putOf(base, draft).estimateUnit).toBe('tokens');
  });

  it('toPut_WhenUnitNotChanged_ShouldNotSendIt', () => {
    const base = toDraft(inUnit('tokens'));
    expect(putOf(base, { ...base, velocityWindow: '4' })).not.toHaveProperty('estimateUnit');
  });

  it('rebase_WhenTeammateSwitchedTheUnitAndIDidNot_ShouldTakeTheirs', () => {
    const base = toDraft(inUnit('points'));
    const next = rebase(inUnit('tokens'), base, { ...base, name: 'Mine' }, saved.states);
    expect(next.draft.estimateUnit).toBe('tokens');
    expect(putOf(next.base, next.draft)).not.toHaveProperty('estimateUnit');
  });

  it('rebase_WhenIPickedAUnit_ShouldKeepMine', () => {
    const base = toDraft(inUnit('points'));
    const draft = { ...base, estimateUnit: 'tokens' as const };
    expect(rebase(inUnit('points'), base, draft, saved.states).draft.estimateUnit).toBe('tokens');
  });

  it('rebase_WhenTeammateSwitchedToTokens_ShouldPutBackAVelocityNobodyCanFix', () => {
    const base = toDraft(inUnit('points'));
    const latest = inUnit('tokens');
    const next = rebase(latest, base, { ...base, velocityWindow: '0' }, saved.states);
    expect(next.draft.velocityWindow).toBe(String(latest.sprints.velocityWindow));
    expect(validate(next.draft, saved.states)).toEqual([]);
  });

  it('pickUnit_WhenTokensPicked_ShouldKeepValidVelocityValuesAndPutBackInvalidOnes', () => {
    const base = toDraft(saved);
    const stored = { velocityWindow: 3, velocityOverride: 12.5 };
    const valid = pickUnit(
      { ...base, velocityWindow: '6', velocityOverride: '' },
      'tokens',
      stored,
    );
    expect(valid).toMatchObject({ velocityWindow: '6', velocityOverride: '' });
    const invalid = { ...base, velocityWindow: '0', velocityOverride: 'lots' };
    expect(pickUnit(invalid, 'tokens', stored)).toMatchObject({
      estimateUnit: 'tokens',
      velocityWindow: '3',
      velocityOverride: '12.5',
    });
    // In points the fields are on screen, so what was typed stays.
    expect(pickUnit(invalid, 'points', stored)).toMatchObject({ velocityWindow: '0' });
  });

  it('sprintsEnabled_WhenUnticked_ShouldBeAChangeAndBeSentWithTheHiddenValuesUnchanged', () => {
    const base = toDraft(saved);
    const draft = { ...base, sprintsEnabled: false };
    expect(changesBetween(base, draft, saved.states)).toEqual([
      { tab: 'general', label: 'Sprints' },
    ]);
    const result = parse(draft, saved.states);
    if ('errors' in result) throw new Error('draft should parse');
    const put = toPut(draft, result.parsed, 'points');
    expect(put.general.sprintsEnabled).toBe(false);
    expect(put.sprints).toEqual(saved.sprints);
  });

  it('rebase_WhenTeammateTurnedSprintsOff_ShouldTakeTheirHiddenValues', () => {
    const base = toDraft(saved);
    const draft = {
      ...base,
      velocityWindow: '0',
      velocityOverride: '9',
      sprintNaming: 'yearQuarterNumber' as const,
    };
    const off = { ...saved, general: { ...saved.general, sprintsEnabled: false } };
    const next = rebase(off, base, draft, saved.states).draft;
    expect(next.sprintsEnabled).toBe(false);
    expect([next.velocityWindow, next.velocityOverride, next.sprintNaming]).toEqual([
      '3',
      '',
      'number',
    ]);
    expect(rebase(saved, base, draft, saved.states).draft.velocityWindow).toBe('0');
  });

  it('rebase_WhenIUntickedSprints_ShouldKeepMyUntick', () => {
    const base = toDraft(saved);
    const latest = { ...saved, general: { ...saved.general, name: 'Theirs' } };
    const next = rebase(latest, base, { ...base, sprintsEnabled: false }, saved.states);
    expect(next.draft.sprintsEnabled).toBe(false);
  });
});

describe('Findings settings', () => {
  it('toPut_WhenFindingsIsTurnedOn_ShouldSendTheSwitchAndTheTrimmedName', () => {
    const draft = { ...toDraft(saved), findingsEnabled: true, findingsAppName: '  Notes App ' };
    const result = parse(draft, saved.states);
    if ('errors' in result) throw new Error('refused');

    const { general } = toPut(draft, result.parsed, 'points');

    expect(general.findingsEnabled).toBe(true);
    expect(general.findingsAppName).toBe('Notes App');
  });

  it('toPut_WhenTheAppNameIsBlank_ShouldSendNullToKeepTheSavedOne', () => {
    const draft = { ...toDraft(saved), findingsAppName: '   ' };
    const result = parse(draft, saved.states);
    if ('errors' in result) throw new Error('refused');

    expect(toPut(draft, result.parsed, 'points').general.findingsAppName).toBeNull();
  });

  it('changesBetween_WhenFindingsAndItsNameChange_ShouldNameBoth', () => {
    const base = toDraft(saved);
    const draft = { ...base, findingsEnabled: true, findingsAppName: 'Notes App' };

    expect(changesBetween(base, draft, saved.states)).toEqual([
      { tab: 'general', label: 'Findings' },
      { tab: 'general', label: 'App name' },
    ]);
  });

  it('rebase_WhenATeammateSaved_ShouldKeepMyFindingsEdits', () => {
    const base = toDraft(saved);
    const mine = { ...base, findingsEnabled: true, findingsAppName: 'Notes App' };

    const { draft } = rebase(saved, base, mine, saved.states);

    expect(draft.findingsEnabled).toBe(true);
    expect(draft.findingsAppName).toBe('Notes App');
  });

  it('rebase_WhenATeammateTurnedFindingsOff_ShouldDropMyUnsavedName', () => {
    const on = {
      ...saved,
      general: { ...saved.general, findingsEnabled: true, findingsAppName: 'Notes App' },
    };
    const off = { ...on, general: { ...on.general, findingsEnabled: false } };
    const base = toDraft(on);

    const { draft } = rebase(off, base, { ...base, findingsAppName: 'ExampleApp' }, on.states);

    expect(draft.findingsEnabled).toBe(false);
    expect(draft.findingsAppName).toBe('Notes App');
  });

  it('appNameFrom_WhenTheNameIsLongOrHasControlCharacters_ShouldCutItAsTheServerDoes', () => {
    expect(appNameFrom(' Notes\u0007 App ')).toBe('Notes App');
    expect(appNameFrom('a'.repeat(70))).toBe('a'.repeat(60));
    expect(appNameFrom(`${'a'.repeat(59)}😀`)).toBe('a'.repeat(59));
    expect(appNameFrom(`${'a'.repeat(59)} b`)).toBe('a'.repeat(59));
  });
});
