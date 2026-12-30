import { expect, test } from '@playwright/experimental-ct-react';
import { promptsTestIds as ids } from '../testIds';
import { FileSource } from './FileSource';

const python = 'def cue(x):\n    return "x"\n';

test('FileSource_WhenPython_ShouldColourKeywords', async ({ mount }) => {
  const component = await mount(<FileSource name="stage.PY" text={python} label="stage.py" />);

  // github-light's keyword colour, and the plain name beside it.
  await expect(component.getByText('def', { exact: true })).toHaveCSS('color', 'rgb(215, 58, 73)');
  await expect(component.getByText('cue')).not.toHaveCSS('color', 'rgb(215, 58, 73)');
});

test('FileSource_WhenMarkdown_ShouldShowHeadingsAndBlanks', async ({ mount }) => {
  const component = await mount(
    <FileSource
      name="clips.md"
      text={'## Recording a clip\n\nUse {{logo_block}}.'}
      label="clips.md"
    />,
  );

  await expect(component.getByTestId(ids.sourceHeading)).toHaveText('## Recording a clip');
  await expect(component.getByTestId(ids.sourcePlaceholder)).toHaveText('{{logo_block}}');
});

test('FileSource_WhenExtensionIsUnknown_ShouldShowPlainText', async ({ mount }) => {
  const component = await mount(<FileSource name="data.zzz" text={python} label="data.zzz" />);

  await expect(component.getByTestId('prompts-file-source-loading')).toHaveCount(0);
  await expect(component.getByText('def cue(x):', { exact: true })).toBeVisible();
  // A coloured keyword is an element of its own.
  await expect(component.getByText('def', { exact: true })).toHaveCount(0);
});

test('FileSource_WhenTextHoldsHtml_ShouldNotRenderIt', async ({ mount, page }) => {
  const html = '<img src="x" data-testid="injected">';
  const component = await mount(<FileSource name="page.html" text={html} label="page.html" />);

  await expect(component.getByTestId('prompts-file-source-loading')).toHaveCount(0);
  await expect(component).toContainText(html);
  await expect(page.getByTestId('injected')).toHaveCount(0);
});

test('FileSource_WhenMarkdownIsSpelledOut_ShouldShowItAsMarkdown', async ({ mount, page }) => {
  await mount(<FileSource name="clips.markdown" text="## Recording" label="clips.markdown" />);

  await expect(page.getByTestId('prompts-file-source-markdown')).toHaveText('## Recording');
  await expect(page.getByTestId(ids.sourceText)).toHaveCount(0);
});

test('FileSource_WhenShowingCode_ShouldSetItAsTheMockUpDoes', async ({ mount }) => {
  const component = await mount(<FileSource name="stage.py" text={python} label="stage.py" />);
  const keyword = component.getByText('def', { exact: true });

  await expect(keyword).toHaveCSS('font-size', '12px');
  const outer = (await component.boundingBox())!;
  const first = (await keyword.boundingBox())!;
  // The package adds one character of the machine's own monospace font to our inset, so allow for its width.
  expect(Math.abs(first.x - outer.x - 12)).toBeLessThanOrEqual(1.5);
  expect(Math.abs(first.y - outer.y - 12)).toBeLessThanOrEqual(3);
});

test('FileSource_WhenMarkdownIsLong_ShouldScrollWithinTheScreen', async ({ mount, page }) => {
  await mount(<FileSource name="long.md" text={'A line.\n'.repeat(500)} label="long.md" />);
  const text = page.getByTestId('prompts-file-source-markdown');
  const limit = page.viewportSize()!.height * 0.7;

  expect((await text.boundingBox())!.height).toBeLessThanOrEqual(limit + 1);
  await text.focus();
  await page.keyboard.press('End');
  await expect.poll(() => text.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
});

test('FileSource_WhenCodeIsNotDrawnYet_ShouldKeepThePlainText', async ({ mount, page }) => {
  // The grammar is held back, so the highlighter can't draw until the test lets it.
  let release = () => {};
  const held = new Promise<void>((resolve) => (release = resolve));
  const asked = page.waitForRequest(/\/python-[^/]*\.js$/);
  await page.route(/\/python-[^/]*\.js$/, async (route) => {
    await held;
    await route.continue();
  });
  const component = await mount(
    <FileSource name="stage.py" text={'def cue(x):\n'.repeat(20)} label="stage.py" />,
  );
  await asked;
  const plain = page.getByTestId('prompts-file-source-loading');

  await expect(plain).toBeVisible();
  const before = (await component.boundingBox())!.height;
  expect(before).toBeGreaterThan(300);

  release();
  await expect(plain).toHaveCount(0);
  await expect(component.getByText('def', { exact: true }).first()).toBeVisible();
  expect(Math.abs((await component.boundingBox())!.height - before)).toBeLessThanOrEqual(8);
});
