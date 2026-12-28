// One contact sheet per page-screenshot spec (SHIP-2452): every shot's light and dark baselines, its phone twin's light
// and dark (from the .phone.spec.tsx counterpart) and an optional mock-up, side by side on one PNG, so checking every
// variant costs one image read. A shot with a light baseline but no dark one (or the other way round) is listed as
// missing on its sheet.
//
// With --before, also one retake sheet per spec whose baselines changed (SHIP-2938): each changed shot's old baseline, new
// shot and pixel diff side by side. Unchanged shots are left off it, and a spec with none changed gets no retake sheet.
//
//   node scripts/page-shot-sheet.mjs [--mockup <png>]… [--before <dir>] <spec or directory>…
//
// <dir> holds the old baselines under the same paths as here (src/pages/screenshots/<spec>-snapshots/<shot>.png). Run by scripts/update-page-shots.sh --sheet inside the Playwright image, after the run. Specs are paths relative to
// src/ShipLean.Client; a directory stands for every *.spec.tsx in it. A spec and its .phone.spec.tsx twin share one
// sheet. A mock-up goes on the row whose shot it is named after (design/screens/<shot>.light.png), else on a row of its
// own. Writes test-results/page-shot-sheets/<spec>.png and <spec>.retakes.png (and the .html each was shot from).
import {
  existsSync,
  mkdirSync,
  readdirSync,
  readFileSync,
  rmSync,
  statSync,
  writeFileSync,
} from 'node:fs';
import path from 'node:path';
import process from 'node:process';
import { pathToFileURL } from 'node:url';

export const OUT_DIR = 'test-results/page-shot-sheets';

// <shot>-<theme>[-<size>]-<os>.png: a few specs put a size after the theme (meeting-header-dark-390-linux.png).
const SHOT = /^(.+)-(light|dark)(?:-([a-z0-9-]+))?-[a-z0-9]+\.png$/;
const MOCKUP = /^(.+)\.(light|dark)\.png$/;

/**
 * `settings-demos-dark-linux.png` → { shot: 'settings-demos', theme: 'dark' }; a size after the theme stays in the
 * shot name (`meeting-header-dark-390-linux.png` → 'meeting-header-390'); null for anything else.
 */
export function parseShot(file) {
  const m = SHOT.exec(file);
  return m ? { shot: m[3] ? `${m[1]}-${m[3]}` : m[1], theme: m[2] } : null;
}

/** `foo/demos.phone.spec.tsx` and `foo/demos.spec.tsx` → `foo/demos`; null for a file that is not a spec. */
export function specBase(spec) {
  const m = /^(.+?)(\.phone)?\.spec\.tsx$/.exec(spec);
  return m ? m[1] : null;
}

/**
 * Groups specs by base, so a spec and its phone twin make one sheet: [{ base, desktop, phone }] where desktop and phone
 * are the spec paths that exist (`exists(path)`), or null.
 */
export function groupSpecs(specs, exists) {
  const bases = [];
  for (const spec of specs) {
    const base = specBase(spec);
    if (base !== null && !bases.includes(base)) bases.push(base);
  }
  return bases.map((base) => {
    const desktop = `${base}.spec.tsx`;
    const phone = `${base}.phone.spec.tsx`;
    return { base, desktop: exists(desktop) ? desktop : null, phone: exists(phone) ? phone : null };
  });
}

function byShot(files) {
  const shots = new Map();
  const other = [];
  for (const file of [...files].sort()) {
    const parsed = parseShot(file);
    if (parsed === null) {
      other.push(file);
      continue;
    }
    if (!shots.has(parsed.shot)) shots.set(parsed.shot, {});
    shots.get(parsed.shot)[parsed.theme] = file;
  }
  return { shots, other };
}

/**
 * Pairs one sheet's snapshot files. desktopFiles and phoneFiles are the file names in the two -snapshots folders, or
 * null when that spec does not exist. Returns one row per shot name, the desktop and phone files for each theme, and
 * `missing`: each theme twin that is absent (`<shot> dark`, `<shot> phone light`). A shot with no phone version at all
 * is not missing (most desktop shots have none); `other` holds files that are not `<shot>-<light|dark>-<os>.png`.
 */
export function pairShots(desktopFiles, phoneFiles) {
  const desktop = byShot(desktopFiles ?? []);
  const phone = byShot(phoneFiles ?? []);
  const names = [...new Set([...desktop.shots.keys(), ...phone.shots.keys()])].sort();
  const missing = [];
  const rows = names.map((shot) => {
    const d = desktop.shots.get(shot) ?? null;
    const p = phone.shots.get(shot) ?? null;
    for (const [variant, label] of [
      [d, ''],
      [p, ' phone'],
    ]) {
      if (variant === null) continue;
      if (!variant.light) missing.push(`${shot}${label} light`);
      if (!variant.dark) missing.push(`${shot}${label} dark`);
    }
    return {
      shot,
      desktop: d === null ? null : { light: d.light ?? null, dark: d.dark ?? null },
      phone: p === null ? null : { light: p.light ?? null, dark: p.dark ?? null },
    };
  });
  return { rows, missing, other: [...desktop.other, ...phone.other] };
}

/** Matches mock-ups to rows by name: { byShot: Map(shot → { light, dark }), unmatched: [path] }. */
export function matchMockups(mockups, shotNames) {
  const matched = new Map();
  const unmatched = [];
  for (const mockup of mockups) {
    const m = MOCKUP.exec(path.basename(mockup));
    if (m && shotNames.includes(m[1])) {
      if (!matched.has(m[1])) matched.set(m[1], {});
      matched.get(m[1])[m[2]] = mockup;
    } else {
      unmatched.push(mockup);
    }
  }
  return { byShot: matched, unmatched };
}

/**
 * The shots of one snapshot folder that differ from their old baseline, by file name: [{ file, kind }] where kind is
 * 'retaken', 'new' (no old baseline) or 'deleted'. `same(file)` says whether a file in both lists is unchanged.
 */
export function findRetakes(beforeFiles, afterFiles, same) {
  return [...new Set([...beforeFiles, ...afterFiles])].sort().flatMap((file) => {
    if (!beforeFiles.includes(file)) return [{ file, kind: 'new' }];
    if (!afterFiles.includes(file)) return [{ file, kind: 'deleted' }];
    return same(file) ? [] : [{ file, kind: 'retaken' }];
  });
}

/**
 * Compares two RGBA images ({ width, height, data }) pixel by pixel, from the top left. The result is as large as both
 * together: red where they differ or only one has a pixel, else a faded grey copy. `changed` counts the red pixels and
 * `box` is the area they lie in (null when there are none). Runs inside the page, so it uses nothing from this file.
 */
export function diffPixels(before, after) {
  const width = Math.max(before.width, after.width);
  const height = Math.max(before.height, after.height);
  const data = new Uint8ClampedArray(width * height * 4);
  const box = { left: width, top: height, right: -1, bottom: -1 };
  let changed = 0;
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const inBefore = x < before.width && y < before.height;
      const inAfter = x < after.width && y < after.height;
      if (!inBefore && !inAfter) continue;
      const b = (y * before.width + x) * 4;
      const a = (y * after.width + x) * 4;
      const out = (y * width + x) * 4;
      data[out + 3] = 255;
      if (
        inBefore &&
        inAfter &&
        [0, 1, 2, 3].every((c) => before.data[b + c] === after.data[a + c])
      ) {
        const grey = (after.data[a] + after.data[a + 1] + after.data[a + 2]) / 3;
        data.fill(255 - (255 - grey) / 4, out, out + 3);
        continue;
      }
      data[out] = 255;
      changed++;
      box.left = Math.min(box.left, x);
      box.top = Math.min(box.top, y);
      box.right = Math.max(box.right, x);
      box.bottom = Math.max(box.bottom, y);
    }
  }
  return { width, height, data, changed, box: changed > 0 ? box : null };
}

const escape = (s) =>
  s.replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);

function cell(src, note, kind) {
  if (src) return `<td class="${kind}"><img src="${escape(src)}"></td>`;
  return `<td class="${kind} gap${note === 'missing' ? ' missing' : ''}">${note}</td>`;
}

function renderHtml({ title, rows, missing, other, mockups, hasPhone, srcOf }) {
  const hasMockup = mockups.byShot.size > 0 || mockups.unmatched.length > 0;
  const head = [
    '<th>shot</th><th>light</th><th>dark</th>',
    hasPhone ? '<th>phone light</th><th>phone dark</th>' : '',
    hasMockup ? '<th>mock-up light</th><th>mock-up dark</th>' : '',
  ].join('');
  const body = rows.map(({ shot, desktop, phone }) => {
    const m = mockups.byShot.get(shot);
    const desktopCells = desktop
      ? cell(srcOf('desktop', desktop.light), 'missing', 'wide') +
        cell(srcOf('desktop', desktop.dark), 'missing', 'wide')
      : cell(null, 'no desktop shot', 'wide') + cell(null, 'no desktop shot', 'wide');
    const phoneCells = !hasPhone
      ? ''
      : phone
        ? cell(srcOf('phone', phone.light), 'missing', 'narrow') +
          cell(srcOf('phone', phone.dark), 'missing', 'narrow')
        : cell(null, 'no phone shot', 'narrow') + cell(null, 'no phone shot', 'narrow');
    const mockupCells = !hasMockup
      ? ''
      : cell(m?.light && srcOf('mockup', m.light), '', 'wide') +
        cell(m?.dark && srcOf('mockup', m.dark), '', 'wide');
    return `<tr><th class="name">${escape(shot)}</th>${desktopCells}${phoneCells}${mockupCells}</tr>`;
  });
  const span = 3 + (hasPhone ? 2 : 0) + (hasMockup ? 2 : 0);
  const extra = mockups.unmatched.map(
    (f) =>
      `<tr><th class="name">mock-up ${escape(path.basename(f))}</th><td class="wide" colspan="${span - 1}"><img src="${escape(srcOf('mockup', f))}"></td></tr>`,
  );
  const notes = [
    missing.length > 0
      ? `<p class="missing">Missing: ${missing.map(escape).join(', ')}</p>`
      : '<p>Missing: none</p>',
    other.length > 0 ? `<p>Not a light/dark shot: ${other.map(escape).join(', ')}</p>` : '',
  ].join('');
  return `<!doctype html><html><head><meta charset="utf-8"><title>${escape(title)}</title><style>
body { margin: 12px; font: 13px/1.3 system-ui, sans-serif; background: #fff; color: #111; }
h1 { font-size: 16px; margin: 0 0 6px; }
p { margin: 0 0 6px; }
table { border-collapse: collapse; }
th, td { border: 1px solid #ccc; padding: 4px; vertical-align: top; text-align: left; }
th.name { width: 180px; min-width: 180px; overflow-wrap: anywhere; font-weight: 600; font-size: 15px; }
td.wide img { width: 420px; display: block; }
td.narrow img { width: 160px; display: block; }
td.wide.gap { width: 420px; }
td.narrow.gap { width: 160px; }
.gap { color: #777; font-style: italic; }
.missing { color: #b00020; font-weight: 600; font-style: normal; }
</style></head><body><h1>${escape(title)}</h1>${notes}<table><tr>${head}</tr>${body.join('')}${extra.join('')}</table></body></html>`;
}

/**
 * The retake sheet: one row per retake, { label, note, width, before, after, diff }, where before, after and diff are
 * { src, width } (the shown width) or null, and `width` is the width of each of the three columns.
 */
export function renderRetakesHtml(title, retakes) {
  const rows = retakes.map(({ label, note, width, before, after, diff }) => {
    const figure = (name, image, gap) =>
      `<figure style="width: ${width}px"><figcaption>${name}</figcaption>${
        image ? `<img src="${escape(image.src)}" style="width: ${image.width}px">` : `<i>${gap}</i>`
      }</figure>`;
    return `<section><h2>${escape(label)}</h2><p>${escape(note)}</p><div>${[
      figure('old', before, 'no old baseline'),
      figure('new', after, 'deleted'),
      figure('diff', diff, 'nothing to compare'),
    ].join('')}</div></section>`;
  });
  return `<!doctype html><html><head><meta charset="utf-8"><title>${escape(title)}</title><style>
body { margin: 0; padding: 12px; width: fit-content; font: 14px/1.3 system-ui, sans-serif; background: #fff; color: #111; }
h1 { font-size: 18px; margin: 0 0 8px; }
h2 { font-size: 16px; margin: 0; }
p { margin: 0 0 4px; }
main { display: flex; flex-wrap: wrap; gap: 12px; }
section { border: 1px solid #ccc; padding: 6px; }
div { display: flex; gap: 6px; align-items: flex-start; }
figure { margin: 0; }
figcaption { font-weight: 600; }
img { display: block; outline: 1px solid #ccc; }
i { color: #b00020; }
</style></head><body><h1>Retakes: ${escape(title)}</h1><main>${rows.join('')}</main></body></html>`;
}

function listPngs(dir) {
  return existsSync(dir) ? readdirSync(dir).filter((f) => f.endsWith('.png')) : [];
}

function expandSpecs(args) {
  const specs = [];
  for (const arg of args) {
    if (existsSync(arg) && statSync(arg).isDirectory()) {
      for (const f of readdirSync(arg).sort()) {
        if (f.endsWith('.spec.tsx')) specs.push(path.join(arg, f));
      }
    } else {
      specs.push(arg);
    }
  }
  return specs;
}

function parseArgs(argv) {
  const mockups = [];
  const specs = [];
  let before = null;
  for (let i = 0; i < argv.length; i++) {
    if (argv[i] === '--mockup') {
      const file = argv[++i];
      if (!file || !existsSync(file)) throw new Error(`no such mock-up: ${file}`);
      mockups.push(file);
    } else if (argv[i] === '--before') {
      before = argv[++i];
      if (!before || !existsSync(before)) throw new Error(`no such folder: ${before}`);
    } else if (argv[i].startsWith('-')) {
      throw new Error(`unknown option ${argv[i]}`);
    } else {
      specs.push(argv[i]);
    }
  }
  return { mockups, before, specs: expandSpecs(specs) };
}

/** Diffs two PNG files in the browser: { before, after } sizes, and unless one is null, `diff` with its PNG as `src`. */
async function diffInPage(page, beforeFile, afterFile) {
  // As data: URLs, because a page may not read the pixels of a file: image.
  const url = (file) => file && `data:image/png;base64,${readFileSync(file).toString('base64')}`;
  return page.evaluate(
    async ([beforeUrl, afterUrl]) => {
      const { document, Image, ImageData, diffPixels: diffImages } = globalThis;
      const canvasOf = (width, height) =>
        Object.assign(document.createElement('canvas'), { width, height });
      const read = async (src) => {
        if (!src) return null;
        const img = Object.assign(new Image(), { src });
        await img.decode();
        const context = canvasOf(img.naturalWidth, img.naturalHeight).getContext('2d');
        context.drawImage(img, 0, 0);
        return context.getImageData(0, 0, img.naturalWidth, img.naturalHeight);
      };
      const size = (image) => image && { width: image.width, height: image.height };
      const [b, a] = [await read(beforeUrl), await read(afterUrl)];
      if (!b || !a) return { before: size(b), after: size(a), diff: null };
      const { width, height, data, changed, box } = diffImages(b, a);
      const canvas = canvasOf(width, height);
      canvas.getContext('2d').putImageData(new ImageData(data, width, height), 0, 0);
      const diff = { width, height, changed, box, src: canvas.toDataURL('image/png') };
      return { before: size(b), after: size(a), diff };
    },
    [url(beforeFile), url(afterFile)],
  );
}

function retakeNote(kind, { before, after, diff }) {
  const size = ({ width, height }) => `${width}×${height}`;
  if (kind === 'new') return `new, ${size(after)}`;
  if (kind === 'deleted') return `deleted, was ${size(before)}`;
  const resized = size(before) === size(after) ? '' : `size ${size(before)} → ${size(after)}, `;
  if (diff.changed === 0) return `${resized}0 pixels differ (only the file's bytes do)`;
  const { left, top, right, bottom } = diff.box;
  return `${resized}${diff.changed} pixels differ, within x ${left}–${right}, y ${top}–${bottom}`;
}

/** Writes <name>.retakes.png for the shots that differ from `before`, or nothing when none do. */
async function writeRetakeSheet(browser, { name, title, before, snapshotDirs, outDir }) {
  const pngFile = path.join(outDir, `${name}.retakes.png`);
  const htmlFile = path.join(outDir, `${name}.retakes.html`);
  for (const stale of [pngFile, htmlFile]) rmSync(stale, { force: true });

  const page = await browser.newPage();
  await page.addScriptTag({ content: diffPixels.toString() });
  const retakes = [];
  let total = 0;
  for (const { dir, phone } of snapshotDirs) {
    const oldDir = path.join(before, dir);
    const [oldFiles, newFiles] = [listPngs(oldDir), listPngs(dir)];
    total += newFiles.length;
    const same = (file) =>
      readFileSync(path.join(oldDir, file)).equals(readFileSync(path.join(dir, file)));
    for (const { file, kind } of findRetakes(oldFiles, newFiles, same)) {
      const oldFile = kind === 'new' ? null : path.join(oldDir, file);
      const newFile = kind === 'deleted' ? null : path.join(dir, file);
      const result = await diffInPage(page, oldFile, newFile);
      // One scale for the row, so a shot that changed size looks it.
      const widest = Math.max(result.before?.width ?? 0, result.after?.width ?? 0);
      const width = Math.min(widest, phone ? 240 : 480);
      const shown = (image, src) =>
        image && { src, width: Math.round((image.width * width) / widest) };
      const href = (f) => f && pathToFileURL(path.resolve(f)).href;
      retakes.push({
        label: phone ? `phone ${file}` : file,
        note: retakeNote(kind, result),
        width,
        before: shown(result.before, href(oldFile)),
        after: shown(result.after, href(newFile)),
        diff: shown(result.diff, result.diff?.src),
      });
    }
  }
  if (retakes.length === 0) {
    process.stdout.write(`retakes: none, all ${total} shots of ${title} are as they were\n`);
    return;
  }
  writeFileSync(htmlFile, renderRetakesHtml(title, retakes));
  // One desktop retake across, or two when there are many, as Chromium cannot shoot a page taller than 16384px.
  await page.setViewportSize({ width: retakes.length > 12 ? 2992 : 1504, height: 600 });
  await page.goto(pathToFileURL(htmlFile).href, { waitUntil: 'load' });
  await page.locator('body').screenshot({ path: pngFile });
  await page.close();
  process.stdout.write(
    `retakes: ${path.join(OUT_DIR, path.basename(pngFile))} (${retakes.length} changed, look at each)\n` +
      retakes.map(({ label, note }) => `  ${label}: ${note}\n`).join(''),
  );
}

async function main() {
  const { mockups, before, specs } = parseArgs(process.argv.slice(2));
  const groups = groupSpecs(specs, existsSync);
  if (groups.length === 0) throw new Error('no specs to make a sheet for');
  mkdirSync(OUT_DIR, { recursive: true });
  const outDir = path.resolve(OUT_DIR);
  const { chromium } = await import('playwright');
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage({ viewport: { width: 800, height: 600 } });
    for (const { base, desktop, phone } of groups) {
      const desktopDir = desktop && `${desktop}-snapshots`;
      const phoneDir = phone && `${phone}-snapshots`;
      const { rows, missing, other } = pairShots(
        desktop && listPngs(desktopDir),
        phone && listPngs(phoneDir),
      );
      const matched = matchMockups(
        mockups,
        rows.map((r) => r.shot),
      );
      const srcOf = (kind, file) =>
        file &&
        pathToFileURL(
          path.resolve(
            kind === 'mockup' ? file : path.join(kind === 'phone' ? phoneDir : desktopDir, file),
          ),
        ).href;
      const title = [desktop, phone].filter(Boolean).join(' + ');
      const html = renderHtml({
        title,
        rows,
        missing,
        other,
        mockups: matched,
        hasPhone: phone !== null,
        srcOf,
      });
      const name = path.basename(base);
      const htmlFile = path.join(outDir, `${name}.html`);
      writeFileSync(htmlFile, html);
      await page.goto(pathToFileURL(htmlFile).href, { waitUntil: 'load' });
      const pngFile = path.join(outDir, `${name}.png`);
      await page.screenshot({ path: pngFile, fullPage: true });
      process.stdout.write(
        `sheet: ${path.join(OUT_DIR, `${name}.png`)} (${rows.length} shots, ${missing.length} missing${missing.length > 0 ? `: ${missing.join(', ')}` : ''})\n`,
      );
      if (before !== null) {
        const snapshotDirs = [
          { dir: desktopDir, phone: false },
          { dir: phoneDir, phone: true },
        ].filter(({ dir }) => dir !== null);
        await writeRetakeSheet(browser, { name, title, before, snapshotDirs, outDir });
      }
    }
  } finally {
    await browser.close();
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  main().catch((err) => {
    process.stderr.write(`${err.message}\n`);
    process.exit(1);
  });
}
