// One contact sheet per page-screenshot spec (SHIP-2452): every shot's light and dark baselines, its phone twin's light
// and dark (from the .phone.spec.tsx counterpart) and an optional mock-up, side by side on one PNG, so checking every
// variant costs one image read. A shot with a light baseline but no dark one (or the other way round) is listed as
// missing on its sheet.
//
//   node scripts/page-shot-sheet.mjs [--mockup ../../design/screens/<x>.png]… <spec or directory>…
//
// Run by scripts/update-page-shots.sh --sheet inside the Playwright image, after the run. Specs are paths relative to
// src/ShipLean.Client; a directory stands for every *.spec.tsx in it. A spec and its .phone.spec.tsx twin share one
// sheet. A mock-up goes on the row whose shot it is named after (design/screens/<shot>.light.png), else on a row of its
// own. Writes test-results/page-shot-sheets/<spec>.png (and the .html it was shot from).
import { existsSync, mkdirSync, readdirSync, statSync, writeFileSync } from 'node:fs';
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
  for (let i = 0; i < argv.length; i++) {
    if (argv[i] === '--mockup') {
      const file = argv[++i];
      if (!file || !existsSync(file)) throw new Error(`no such mock-up: ${file}`);
      mockups.push(file);
    } else if (argv[i].startsWith('-')) {
      throw new Error(`unknown option ${argv[i]}`);
    } else {
      specs.push(argv[i]);
    }
  }
  return { mockups, specs: expandSpecs(specs) };
}

async function main() {
  const { mockups, specs } = parseArgs(process.argv.slice(2));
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
      const html = renderHtml({
        title: [desktop, phone].filter(Boolean).join(' + '),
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
