import { expect } from '@playwright/experimental-ct-react';
import {
  builtInFiles,
  builtInFilesShortPage,
  customFilesPage,
  customWithFiles,
  filesAssembled,
  filesHistory,
  updateFilesPage,
} from '../../features/prompts/ct/promptFilesVariants';
import { withPrompt } from '../../features/prompts/ct/promptVariants';
import { adminPage } from '../../features/prompts/ct/promptsData';
import { promptsTestIds as ids } from '../../features/prompts/testIds';
import { projectSettings } from './fixtures/workItemSettings';
import fx from './fixtures/waysOfWorking.fixture.json' with { type: 'json' };
import { stubShell } from './shellStub';
import { pageShots, type Page } from './shoot';

// Ways of working (design/screens/prompts*.png, states from design/screenshots.sh): the stage strip, the prompt full
// width, and each tab, dialog and editor state. Driven by fixtures/waysOfWorking.fixture.json, so a shot differs from
// its mock-up only in UI. Baselines are regenerated in the CI image by scripts/update-page-shots.sh.
const ROUTE = '/p/SHIP/ways-of-working';

async function arrange(page: Page, canEdit = true) {
  await stubShell(page);
  await page.route('**/api/projects/p1/settings', (r) => r.fulfill({ json: projectSettings }));
  await page.route('**/api/projects/*/prompts', (r) =>
    r.fulfill({ json: { ...fx.page, canEdit } }),
  );
  await page.route('**/api/projects/*/prompts/*/history', (r) => r.fulfill({ json: fx.history }));
  await page.route('**/api/projects/*/prompts/*/assembled**', (r) =>
    r.fulfill({ json: fx.assembled }),
  );
  await page.route('**/api/projects/*/usage/**', (r) => r.fulfill({ status: 204 }));
  await page.route('**/api/**/markdown**', (r) =>
    r.fulfill({ json: { html: '<p>(rendered)</p>' } }),
  );
}

// Every shot waits for the page and the open prompt before its act step runs.
async function ready(page: Page) {
  await expect(page.getByTestId(ids.header)).toBeVisible();
  await expect(page.getByTestId(ids.detailName)).toBeVisible();
}

// fill() leaves the editor focused and scrolled to its end; a shot shows the editor's top at rest, as the mock-up does.
async function atRest(page: Page) {
  await page.getByTestId(ids.editorText).evaluate((el: HTMLTextAreaElement) => {
    el.blur();
    el.scrollTop = 0;
  });
  await page.evaluate(() => window.scrollTo(0, 0));
}

// A prompt with files (design: prompt-files.html), from the component tests' sample data.
const FILES_ROUTE = `${ROUTE}?prompt=sprintDemo`;

// The sample text holds no placeholders, so the editor would list all of them as missing.
const filledFilesPage = withPrompt(customFilesPage, 'sprintDemo', () => ({
  ...customWithFiles,
  custom: {
    ...customWithFiles.custom!,
    text: `# Make the demo\n\n${customWithFiles.placeholders.join('\n')}\n\nBefore you record, read \`recording-clips.md\`.\n`,
  },
}));

async function arrangeFiles(page: Page, served: object) {
  await arrange(page);
  await page.route('**/api/projects/*/prompts', (r) => r.fulfill({ json: served }));
  await page.route('**/api/projects/*/prompts/*/history', (r) => r.fulfill({ json: filesHistory }));
  await page.route('**/api/projects/*/prompts/*/assembled**', (r) =>
    r.fulfill({ json: filesAssembled }),
  );
}

// The page is taller than the window, so a shot starts at the part that shows the files.
async function toTop(page: Page, testId: string) {
  await page.getByTestId(testId).evaluate((el) => el.scrollIntoView({ block: 'start' }));
}

const fileToggle = (page: Page, name: string) =>
  page.getByTestId(ids.fileRow).filter({ hasText: name }).getByTestId(ids.fileToggle);

// The contract's page has this prompt with a short text only. The server sends it with the names ShipLean fills in, the
// parts it inserts and the files it shares with the sprint demo.
const featureDemoPage = withPrompt(adminPage, 'featureDemo', (prompt) => ({
  ...prompt,
  placeholders: [
    'feature_key',
    'intro_block',
    'environment_block',
    'tools_block',
    'voices_block',
    'models_block',
    'level_block',
    'logo_block',
    'tokens_css',
    'assets_block',
    'max_video_mb',
    'music_block',
    'ffmpeg',
    'curl_command',
    'upload_expires',
    'return_block',
    'feature_data_json',
  ].map((name) => `{{${name}}}`),
  insertedParts: ['intro', 'tools', 'models', 'level', 'ffmpeg', 'return', 'start'],
  builtInFiles,
  inUseRef: `built-in@${prompt.builtInHash.slice(0, 8)}`,
  builtInRef: `built-in@${prompt.builtInHash.slice(0, 8)}`,
}));

pageShots([
  // The Feature demo's prompt, the last stage (SHIP-810), which the sample data above predates.
  {
    name: 'prompts-feature-demo',
    route: `${ROUTE}?prompt=featureDemo`,
    shell: true,
    arrange: (p) => arrangeFiles(p, featureDemoPage),
    ready,
  },
  {
    name: 'prompts-files-source',
    route: FILES_ROUTE,
    shell: true,
    arrange: (p) => arrangeFiles(p, builtInFilesShortPage),
    ready,
    act: async (p) => {
      await fileToggle(p, 'recording-clips.md').click();
      await expect(p.getByTestId(ids.fileBody)).toContainText('Recording a clip');
      await toTop(p, ids.tabBar);
    },
  },
  {
    name: 'prompts-files-edit',
    route: FILES_ROUTE,
    shell: true,
    arrange: (p) => arrangeFiles(p, filledFilesPage),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.actionEdit).click();
      await fileToggle(p, 'stage.py').click();
      await toTop(p, ids.editor);
      // The plain stand-in holds the whole text; only the coloured view has a keyword of its own.
      await expect(
        p.getByTestId(ids.fileBody).getByText('import', { exact: true }).first(),
      ).toBeVisible();
    },
  },
  {
    name: 'prompts-files-changes',
    route: FILES_ROUTE,
    shell: true,
    arrange: (p) => arrangeFiles(p, customFilesPage),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.tabYourChanges).click();
      await expect(p.getByTestId(ids.panelYourChanges)).toBeVisible();
      await toTop(p, ids.tabBar);
    },
  },
  {
    name: 'prompts-files-update',
    route: FILES_ROUTE,
    shell: true,
    arrange: (p) => arrangeFiles(p, updateFilesPage),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.tabUpdate).click();
      await expect(p.getByTestId(ids.panelUpdate)).toBeVisible();
      await toTop(p, ids.tabBar);
    },
  },
  {
    name: 'prompts-files-assembled',
    route: FILES_ROUTE,
    shell: true,
    arrange: (p) => arrangeFiles(p, customFilesPage),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.tabAssembled).click();
      await expect(p.getByTestId(ids.assembledFiles)).toBeVisible();
      await toTop(p, ids.tabBar);
    },
  },
  {
    name: 'prompts',
    route: `${ROUTE}?prompt=guide`,
    shell: true,
    arrange: (p) => arrange(p),
    ready: async (p) => {
      await ready(p);
      await expect(p.getByTestId(ids.stageNav)).toBeVisible();
    },
  },
  {
    name: 'prompts-custom',
    route: `${ROUTE}?prompt=brief`,
    shell: true,
    arrange: (p) => arrange(p),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.tabYourChanges).click();
      await expect(p.getByTestId(ids.panelYourChanges)).toBeVisible();
    },
  },
  {
    name: 'prompts-history',
    route: `${ROUTE}?prompt=brief`,
    shell: true,
    arrange: (p) => arrange(p),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.tabHistory).click();
      await expect(p.getByTestId(ids.historyTable)).toBeVisible();
    },
  },
  {
    name: 'prompts-assembled',
    route: `${ROUTE}?prompt=brief`,
    shell: true,
    arrange: (p) => arrange(p),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.tabAssembled).click();
      await expect(p.getByTestId(ids.assembledLayers)).toBeVisible();
    },
  },
  {
    name: 'prompts-merge',
    route: `${ROUTE}?prompt=codeReviewer`,
    shell: true,
    arrange: (p) => arrange(p),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.tabUpdate).click();
      await expect(p.getByTestId(ids.panelUpdate)).toBeVisible();
    },
  },
  {
    name: 'prompts-member',
    route: `${ROUTE}?prompt=codeReviewer`,
    shell: true,
    arrange: (p) => arrange(p, false),
    ready,
  },
  {
    name: 'prompts-revert',
    route: `${ROUTE}?prompt=brief`,
    shell: true,
    arrange: (p) => arrange(p),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.actionUseBuiltIn).click();
      await expect(p.getByTestId(ids.useBuiltInDialog)).toBeVisible();
    },
  },
  {
    name: 'prompts-edit',
    route: `${ROUTE}?prompt=lead`,
    shell: true,
    arrange: (p) => arrange(p),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.actionCustomize).click();
      await p.getByTestId(ids.editorText).fill(fx.edits.lead);
      await expect(p.getByTestId(ids.editorText)).toHaveValue(fx.edits.lead);
      await atRest(p);
    },
  },
  {
    name: 'prompts-tags',
    route: `${ROUTE}?prompt=brief`,
    shell: true,
    arrange: (p) => arrange(p),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.actionEdit).click();
      await p.getByTestId(ids.editorText).fill(fx.edits.brief);
      await expect(p.getByTestId(ids.editorText)).toHaveValue(fx.edits.brief);
      await atRest(p);
    },
  },
  {
    name: 'prompts-search',
    route: `${ROUTE}?prompt=brief`,
    shell: true,
    arrange: (p) => arrange(p),
    ready,
    act: async (p) => {
      await p.getByTestId(ids.searchInput).fill('task_key');
      await expect(p.getByTestId(ids.searchResults)).toBeVisible();
    },
  },
  {
    name: 'prompts-single',
    route: `${ROUTE}?prompt=work`,
    shell: true,
    arrange: (p) => arrange(p),
    ready: async (p) => {
      await ready(p);
      await expect(p.getByTestId(ids.stageWhen)).toBeVisible();
    },
  },
]);
