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

type Box = ReturnType<MountResult['getByTestId']>;

/** Puts the caret at the end of the document. */
async function toEnd(box: Box) {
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
  // A mark half way down, far from the lines in view and from the end.
  const half = full.length / 2;
  const marked = `${full.slice(0, half)}# middle\n${full.slice(half)}`;
  const text = `${marked}${'#'.repeat(65_535 - Buffer.byteLength(marked))}`;

  const { box, reported } = await open(mount, text);
  // Only the lines in view are drawn, which is what keeps typing quick.
  await expect(box).not.toContainText('# middle');
  await toEnd(box);
  await page.keyboard.type('!');
  await expect.poll(() => reported.length).toBe(1);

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

/** Tabs into the editor from the page and types, with no click first. */
async function tabInAndType(page: ReturnType<MountResult['page']>, box: Box) {
  await expect(box).not.toBeFocused();
  await page.keyboard.press('Tab');
  await expect(box).toBeFocused();
  await page.keyboard.type('hi');
}

test('FileEditor_WhenTabbedInto_ShouldTakeWhatIsTyped', async ({ mount, page }) => {
  const { box, reported } = await open(mount, python);

  await tabInAndType(page, box);

  await expect.poll(last(reported)).toBe(`hi${python}`);
});

test('FileEditor_WhenTabbedIntoEmptyFile_ShouldTakeWhatIsTyped', async ({ mount, page }) => {
  const { box, reported } = await open(mount, '');

  await tabInAndType(page, box);

  await expect.poll(last(reported)).toBe('hi');
});

/**
 * Holds the page's animation frames, so the test runs them one at a time. The returned function runs frames until the
 * text box is there, and none after it: what the editor leaves for a later frame has not happened yet.
 */
async function holdFrames(page: ReturnType<MountResult['page']>) {
  const nextFrame = await page.evaluateHandle(() => {
    const real = window.requestAnimationFrame.bind(window);
    const held = new Map<number, FrameRequestCallback>();
    let last = 0;
    window.requestAnimationFrame = (callback) => {
      held.set(++last, callback);
      return last;
    };
    window.cancelAnimationFrame = (frame) => void held.delete(frame);
    // Looking and running are one step, so the box can't arrive between them.
    return () =>
      new Promise<boolean>((done) =>
        real((time) => {
          const shown = [...document.querySelectorAll('*')].some((element) =>
            element.shadowRoot?.querySelector('[role="textbox"]'),
          );
          if (!shown) {
            const due = [...held.values()];
            held.clear();
            due.forEach((callback) => callback(time));
          }
          done(shown);
        }),
      );
  });
  return async () => {
    while (!(await nextFrame.evaluate((next) => next())));
  };
}

test('FileEditor_WhenTabbedIntoAsSoonAsItShows_ShouldTakeWhatIsTyped', async ({ mount, page }) => {
  const runUntilShown = await holdFrames(page);
  const reported: string[] = [];
  await mount(
    <FileEditor
      name="stage.py"
      text=""
      label="Text of stage.py"
      onChange={(next) => reported.push(next)}
    />,
  );
  await runUntilShown();

  await tabInAndType(page, page.getByRole('textbox'));

  await expect.poll(last(reported)).toBe('hi');
});

test('FileEditor_WhenTabbedIntoAReplacedText_ShouldTakeWhatIsTyped', async ({ mount, page }) => {
  const { component, box, reported } = await open(mount, python);
  await component.update(
    <FileEditor
      name="stage.py"
      text="other = 2"
      label="Text of stage.py"
      onChange={(next) => reported.push(next)}
    />,
  );
  await expect(box).toHaveText('other = 2');

  await tabInAndType(page, box);

  await expect.poll(last(reported)).toBe('hiother = 2');
});

test('FileEditor_WhenRenamedAfterTyping_ShouldKeepTheHistory', async ({ mount, page }) => {
  const { component, box, reported } = await open(mount, python);
  await toEnd(box);
  await page.keyboard.type('z');
  await expect.poll(last(reported)).toBe(`${python}z`);

  // Another name and another language.
  await component.update(
    <FileEditor
      name="notes.md"
      text={`${python}z`}
      label="Text of notes.md"
      onChange={(next) => reported.push(next)}
    />,
  );
  await expect(box).toHaveAccessibleName('Text of notes.md');
  await page.keyboard.press('Control+z');

  await expect.poll(last(reported)).toBe(python);
});

test('FileEditor_WhenAnUntouchedFileGetsAnExtension_ShouldColourIt', async ({ mount }) => {
  const { component, box } = await open(mount, python);
  const keyword = box.getByText('def', { exact: true });
  await component.update(
    <FileEditor name="stage" text={python} label="Text of stage" onChange={() => {}} />,
  );
  await expect(keyword).toHaveCount(0);

  await component.update(
    <FileEditor name="stage.py" text={python} label="Text of stage.py" onChange={() => {}} />,
  );

  await expect(keyword).toHaveCSS('color', 'rgb(215, 58, 73)');
});

test('FileEditor_WhenFocusLeavesAfterEscape_ShouldIndentOnTheNextTab', async ({ mount, page }) => {
  const { box, reported } = await open(mount, 'x');
  await toEnd(box);
  await page.keyboard.press('Escape');
  await box.blur();
  await expect(box).not.toBeFocused();

  // Back without a key press, which would disarm Escape by itself.
  await box.focus();
  await page.keyboard.press('Tab');

  await expect.poll(last(reported)).toMatch(/^x\s+$/);
  await expect(box).toBeFocused();
});

test('FileEditor_WhenFindIsClosedWithEscape_ShouldReturnToTheText', async ({ mount, page }) => {
  const { box, reported } = await open(mount, '');
  await toEnd(box);
  await page.keyboard.press('Control+f');
  await expect(box).not.toBeFocused();

  await page.keyboard.press('Escape');

  await expect(box).toBeFocused();
  // The panel's Escape doesn't count for leaving: Tab still indents.
  await page.keyboard.press('Tab');
  await expect.poll(last(reported)).toMatch(/^\s+$/);
});

test('FileEditor_WhenScrolled_ShouldKeepItsNameAndDescription', async ({ mount, page }) => {
  const text = Array.from({ length: 2000 }, (_, line) => `line_${line} = 1\n`).join('');
  const { component, box } = await open(mount, text);
  // A long file opens at its start.
  await expect(box).toContainText('line_0 ');

  // Scrolling draws other lines, with no keystroke and no new props.
  await component.hover();
  await page.mouse.wheel(0, 9000);

  await expect(box).not.toContainText('line_0 ');
  await expect(box).toHaveAccessibleName('Text of stage.py');
  await expect(box).toHaveAccessibleDescription('Press Escape, then Tab, to leave the editor.');
});

test('FileEditor_WhenShown_ShouldSetTheTextAsTheMockUpDoes', async ({ mount }) => {
  const { component, box } = await open(mount, python);
  const line = box.getByText('return').first();

  await expect(line).toHaveCSS('font-size', '12px');
  const outer = (await component.boundingBox())!;
  const first = (await box.getByText('def', { exact: true }).boundingBox())!;
  // The package adds one character of the machine's own monospace font to our inset, so allow for its width.
  expect(Math.abs(first.x - outer.x - 12)).toBeLessThanOrEqual(1.5);
  expect(Math.abs(first.y - outer.y - 12)).toBeLessThanOrEqual(3);
});

/** How far the caret the package draws is from the real one, in px: the larger of across and down. */
function caretError(box: Box) {
  return box.evaluate(async (element) => {
    // The package draws its caret a frame after the selection moves.
    await new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done)));
    const root = element.getRootNode() as ShadowRoot & { getSelection: () => Selection };
    const real = root.getSelection().getRangeAt(0).getBoundingClientRect();
    const drawn = root.querySelector('[data-caret]')!.getBoundingClientRect();
    const middle = (rect: DOMRect) => rect.top + rect.height / 2;
    return Math.max(Math.abs(drawn.left - real.left), Math.abs(middle(drawn) - middle(real)));
  });
}

test('FileEditor_WhenALineWraps_ShouldDrawTheCaretWhereTypingGoes', async ({ mount, page }) => {
  const { box } = await open(mount, `def cue(x): ${'word = 1; '.repeat(40)}`);
  await toEnd(box);
  await page.keyboard.press('Control+Home');

  // Every 13th character of a line that wraps over several rows.
  const errors: number[] = [];
  for (let position = 0; position < 25; position++) {
    for (let step = 0; step < 13; step++) await page.keyboard.press('ArrowRight');
    errors.push(await caretError(box));
  }

  expect(Math.max(...errors)).toBeLessThanOrEqual(2);
});
