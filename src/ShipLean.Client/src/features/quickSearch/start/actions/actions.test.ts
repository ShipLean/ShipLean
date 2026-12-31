import { describe, expect, it, vi } from 'vitest';
import { buildActions, type ActionContext } from './actions';

const context = (over: Partial<ActionContext> = {}): ActionContext => ({
  projectKey: 'SHIP',
  sprintsOn: true,
  theme: 'light',
  prefersDark: false,
  navigate: vi.fn(),
  toggleTheme: vi.fn(),
  ...over,
});

describe('buildActions', () => {
  it('buildActions_WhenProjectOpen_ShouldListAllNineInOrder', () => {
    const navigate = vi.fn();
    const rows = buildActions(context({ navigate }));
    expect(rows.map((r) => r.id)).toEqual([
      'create-epic',
      'create-feature',
      'create-story',
      'create-bug',
      'create-action',
      'go-backlogs',
      'go-boards',
      'go-sprints',
      'toggle-theme',
    ]);
    expect(rows[0].detail).toBe('in SHIP');
    expect(rows[5].detail).toBe('SHIP');
    rows[3].run();
    expect(navigate).toHaveBeenCalledWith('/p/SHIP/backlogs/stories?new=bug');
    rows[4].run();
    expect(navigate).toHaveBeenCalledWith('/p/SHIP/backlogs/stories?new=action');
    const labels = rows.map((r) => r.label);
    expect(labels).toContain('Create action item');
    expect(labels).not.toContain('Create task');
    expect(labels).not.toContain('Create work item');
  });

  it('buildActions_WhenGoToRowsRun_ShouldNavigateToTheirPages', () => {
    const navigate = vi.fn();
    const toggleTheme = vi.fn();
    const rows = buildActions(context({ navigate, toggleTheme }));
    rows.filter((r) => r.id.startsWith('go-')).forEach((r) => r.run());
    expect(navigate.mock.calls).toEqual([
      ['/p/SHIP/backlogs/stories'],
      ['/p/SHIP/boards/stories'],
      ['/p/SHIP/sprints'],
    ]);
    rows.find((r) => r.id === 'toggle-theme')?.run();
    expect(toggleTheme).toHaveBeenCalledTimes(1);
  });

  it('QuickSearch_WhenSprintsOff_ShouldOfferNoSprints', () => {
    const rows = buildActions(context({ sprintsOn: false }));
    expect(rows.map((r) => r.id)).toEqual([
      'create-epic',
      'create-feature',
      'create-story',
      'create-bug',
      'create-action',
      'go-backlogs',
      'go-boards',
      'toggle-theme',
    ]);
  });

  it('buildActions_WhenNoProject_ShouldOfferOnlyToggleTheme', () => {
    const rows = buildActions(context({ projectKey: undefined }));
    expect(rows.map((r) => r.id)).toEqual(['toggle-theme']);
  });

  it('buildActions_WhenQueryTyped_ShouldFilterByLabel', () => {
    // A filter on id or detail instead of label would also keep "Go to Boards" for "ship".
    expect(buildActions(context(), '  GO TO ').map((r) => r.id)).toEqual([
      'go-backlogs',
      'go-boards',
      'go-sprints',
    ]);
    expect(buildActions(context(), 'ship')).toEqual([]);
  });

  it('buildActions_WhenThemeIsOsAndOsIsDark_ShouldOfferLight', () => {
    const toggle = (over: Partial<ActionContext>) =>
      buildActions(context(over)).find((r) => r.id === 'toggle-theme')?.detail;
    expect(toggle({ theme: 'os', prefersDark: true })).toBe('Dark → Light');
    expect(toggle({ theme: 'os', prefersDark: false })).toBe('Light → Dark');
    expect(toggle({ theme: 'light', prefersDark: true })).toBe('Light → Dark');
  });
});
