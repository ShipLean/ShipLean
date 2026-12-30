import { expect, test } from '@playwright/experimental-ct-react';
import type { MountResult } from '@playwright/experimental-ct-react';
import { FileEditor } from './FileEditor';

const python = 'def cue(x):\n    return x\n';

async function open(
  mount: Parameters<Parameters<typeof test>[2]>[0]['mount'],
  text: string,
  hooksConfig?: { theme: 'dark' },
) {
  const reported: string[] = [];
  const component = await mount(
    <FileEditor
      name="stage.py"
      text={text}
      label="Text of stage.py"
      onChange={(next) => reported.push(next)}
    />,
    { hooksConfig },
  );
  const box = component.page().getByTestId('prompts-file-editor-text');
  await expect(box).toBeVisible();
  return { component, box, reported };
}

/** Puts the caret at the end of the document. */
async function toEnd(box: ReturnType<MountResult['getByTestId']>) {
  await box.click();
  await box.page().keyboard.press('Control+End');
}

const last = (reported: readonly string[]) => () => reported.at(-1);

test('FileEditor_WhenTyped_ShouldReportTheExactText', async ({ mount, page }) => {
  const { box, reported } = await open(mount, python);
  await toEnd(box);
  await page.keyboard.type('y = "<b> é 🎬"');
  await page.keyboard.press('Enter');

  await expect.poll(last(reported)).toBe(`${python}y = "<b> é 🎬"\n`);
});

test('FileEditor_WhenPastedWithCrLf_ShouldReportLf', async ({ mount, page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  const { box, reported } = await open(mount, python);
  await toEnd(box);
  await page.evaluate(() => navigator.clipboard.writeText('a = 1\r\nb = 2\r\n'));
  await page.keyboard.press('Control+v');

  await expect.poll(last(reported)).toBe(`${python}a = 1\nb = 2\n`);
});

test('FileEditor_WhenUndoneAndRedone_ShouldFollow', async ({ mount, page }) => {
  const { box, reported } = await open(mount, python);
  await toEnd(box);
  await page.keyboard.type('z');
  await expect.poll(last(reported)).toBe(`${python}z`);

  await page.keyboard.press('Control+z');
  await expect.poll(last(reported)).toBe(python);
  await page.keyboard.press('Control+Shift+z');
  await expect.poll(last(reported)).toBe(`${python}z`);
});

test('FileEditor_WhenTabIsPressed_ShouldIndentOrLeaveAsDecided', async ({ mount, page }) => {
  const { box, reported } = await open(mount, 'x');
  await toEnd(box);
  await page.keyboard.press('Tab');
  await expect.poll(last(reported)).toMatch(/^x\s+$/);
  await expect(box).toBeFocused();

  const indented = reported.length;
  await page.keyboard.press('Escape');
  await page.keyboard.press('Tab');
  await expect(box).not.toBeFocused();
  expect(reported).toHaveLength(indented);
});

test('FileEditor_WhenSelectAllIsTyped_ShouldReplaceTheText', async ({ mount, page }) => {
  const { box, reported } = await open(mount, python);
  await box.click();
  await page.keyboard.press('Control+a');
  await page.keyboard.type('new');

  await expect.poll(last(reported)).toBe('new');
});

test('FileEditor_WhenCtrlSIsPressed_ShouldReachThePage', async ({ mount, page }) => {
  const { box, reported } = await open(mount, python);
  await page.evaluate(() => {
    document.addEventListener('keydown', (event) => {
      if (event.ctrlKey && event.key === 's') {
        event.preventDefault();
        document.body.dataset.saved = 'yes';
      }
    });
  });
  await toEnd(box);
  await page.keyboard.press('Control+s');

  await expect.poll(() => page.evaluate(() => document.body.dataset.saved)).toBe('yes');
  expect(reported).toHaveLength(0);
});

test('FileEditor_WhenGivenALabel_ShouldHaveThatName', async ({ mount }) => {
  const { box } = await open(mount, python);

  await expect(box).toHaveRole('textbox');
  await expect(box).toHaveAccessibleName('Text of stage.py');
});

test('FileEditor_WhenTheTextIs64Kb_ShouldKeepEveryByte', async ({ mount, page }) => {
  const line = `value = "${'é'.repeat(20)}"  # note\n`;
  const bytes = Buffer.byteLength(line);
  const full = line.repeat(Math.floor(65_536 / bytes) - 1);
  const text = `${full}${'#'.repeat(65_528 - Buffer.byteLength(full))}\n# last`;

  const started = Date.now();
  const { box, reported } = await open(mount, text);
  const opened = Date.now();
  // Only the lines in view are drawn, which is what keeps typing quick.
  await expect(box).not.toContainText('# last');
  await toEnd(box);
  await page.keyboard.type('!');
  await expect.poll(() => reported.length).toBe(1);
  console.log(`64 KB: opened in ${opened - started} ms, first key in ${Date.now() - opened} ms`);

  expect(reported[0]).toBe(`${text}!`);
  expect(Buffer.byteLength(reported[0])).toBe(65_536);
});

/** The colour of the ring drawn over the editor. */
function ring(component: MountResult) {
  return component.evaluate((element) => getComputedStyle(element, '::after').borderTopColor);
}

test('FileEditor_WhenFocused_ShouldShowIt', async ({ mount }) => {
  const { component, box } = await open(mount, python);
  await expect.poll(() => ring(component)).toBe('rgba(0, 0, 0, 0)');

  await box.click();

  // The accent colour.
  await expect.poll(() => ring(component)).toBe('rgb(37, 99, 201)');
});

test('FileEditor_WhenInvalid_ShouldSaySo', async ({ mount }) => {
  const component = await mount(
    <FileEditor name="stage.py" text={python} label="Text" invalid onChange={() => {}} />,
  );
  const box = component.page().getByTestId('prompts-file-editor-text');

  await expect(box).toHaveAttribute('aria-invalid', 'true');
  // The danger colour.
  await expect.poll(() => ring(component)).toBe('rgb(194, 53, 59)');
});

test('FileEditor_WhenTheTextIsReplacedFromOutside_ShouldShowTheNewText', async ({ mount }) => {
  const { component, box } = await open(mount, python);

  await component.update(
    <FileEditor name="stage.py" text="other = 2" label="Text of stage.py" onChange={() => {}} />,
  );

  await expect(box).toHaveText('other = 2');
});

test('FileEditor_WhenItsOwnTextComesBack_ShouldKeepTheHistory', async ({ mount, page }) => {
  const { component, box, reported } = await open(mount, python);
  await toEnd(box);
  await page.keyboard.type('z');
  await expect.poll(last(reported)).toBe(`${python}z`);

  // What the page does with a report: it gives the text straight back.
  await component.update(
    <FileEditor
      name="stage.py"
      text={`${python}z`}
      label="Text of stage.py"
      onChange={(next) => reported.push(next)}
    />,
  );
  await page.keyboard.press('Control+z');

  await expect.poll(last(reported)).toBe(python);
});

test('FileEditor_WhenDark_ShouldUseTheDarkColours', async ({ mount }) => {
  const { box } = await open(mount, python, { theme: 'dark' });

  // github-dark's keyword colour.
  await expect(box.getByText('def', { exact: true })).toHaveCSS('color', 'rgb(249, 117, 131)');
});
