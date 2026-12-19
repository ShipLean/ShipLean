import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import type { DesignMockupFeatureDto, DesignMockupsDto } from '@shiplean/core/api/design';
import { mockupFeatures } from './design';

// The design under review in the page shots (design/screens/design-assets/setup-choices.html, cut down to the parts the
// review states point at). It carries the three scripts the server injects before </body> (DesignReviewScript), so the
// frame behaves as in production. v4 drops the parts comments 2 and 4 pointed at, as the mock-up's v4 does.
// Playwright runs the spec in Node, from the client folder: the scripts are read from the server's embedded files.
const frameFile = (file: string) =>
  readFileSync(
    resolve(process.cwd(), '../ShipLean.WebApi/Features/DesignReview/Frame', file),
    'utf8',
  );
const script = `<script>(function () {\n'use strict';\n${['bridge.js', 'choices.js', 'annotate.js'].map(frameFile).join('\n')}\n})();</script>`;

const option = (question: string, value: string, name: string, cost: string, extra = '') =>
  `<label class="opt"><input type="radio" name="${question}" value="${value}"><span class="x"><span class="n">${name}</span>${extra}<span class="cost">${cost}</span></span></label>`;

const form = (question: string, body: string) =>
  `<form data-lavish-question="${question}"><div class="opts">${body}</div><div class="go"><button type="submit">Use this answer</button><span class="state"></span></div></form>`;

export const designPage = (
  version: 3 | 4,
) => `<!doctype html><html lang="en"><head><meta charset="utf-8">
<style>
:root{--g:#faf7f2;--p:#fff;--e:#e8e1d6;--i:#1d1a17;--m:#6b635a;--s:#c8401e;--ok:#1c7a4d}
@media (prefers-color-scheme:dark){:root{--g:#151210;--p:#1e1a17;--e:#3d3530;--i:#f3eee7;--m:#a89f95;--s:#f0643f;--ok:#6fcf9b}}
*{box-sizing:border-box}html{background:var(--g)}body{margin:0;padding:26px 30px 120px;color:var(--i);font:14px/1.5 system-ui,sans-serif}
h1{margin:0 0 6px;font-size:23px}h2{margin:0;font-size:16px}p{margin:0}.lede{color:var(--m);max-width:620px}
section{margin-top:26px;display:grid;gap:12px}.q{display:flex;gap:10px;align-items:baseline}.b{font:700 11px/18px monospace;border:1px solid var(--e);border-radius:5px;padding:0 6px}
.opts{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px}.opt{display:grid;gap:8px;padding:14px;background:var(--p);border:1px solid var(--e);border-radius:10px;cursor:pointer}
.opt:has(:checked){border-color:var(--s)}.x{display:grid;gap:7px}.n{font-weight:700}.cost{color:var(--m)}.card{border:1px solid var(--e);border-radius:8px;padding:8px 10px;background:var(--g)}
.go{display:flex;align-items:center;gap:12px;min-height:34px}.go button{border:0;border-radius:8px;background:var(--s);color:#fff;font:600 13px/1 system-ui;padding:10px 15px}
.txt{width:100%;border:1px solid var(--e);border-radius:8px;background:var(--p);color:inherit;font:inherit;padding:9px 11px}
</style></head><body>
<h1 id="title">First-run setup: three things to settle</h1>
<p class="lede" id="lede">A new person signs in on their phone and walks through five short steps. Every step can be skipped. ${version === 3 ? '<span id="lede-2">These choices change what they see first and what happens to the steps they skip.</span>' : 'The choices below settle what they see first.'}</p>
<section id="skipped"><div class="q"><span class="b">D4</span><h2 id="skipped-h">What happens to the steps someone skips?</h2></div>
${form(
  'D4',
  option(
    'D4',
    'recommended',
    'A card on Recordings',
    'Skipped steps wait on a card where people already look.',
    '<span class="card" id="shot-card">Finish setting up ×</span>',
  ) +
    option(
      'D4',
      'alternative:1',
      'Only in Settings',
      '<span id="cost-settings">Cost: most people won’t open Settings, so the steps are lost.</span>',
    ),
)}
<p class="lede" id="cost-card">${version === 3 ? 'Each skipped step takes <span id="two-min">about 2 minutes each</span> to finish later.' : 'Each skipped step is quick to finish later.'}</p></section>
<section id="first"><div class="q"><span class="b">D5</span><h2>What does the first step show?</h2></div>
${form('D5', option('D5', 'recommended', 'The language picker', 'Choose once, then it is out of the way.') + option('D5', 'alternative:1', 'The microphone check', 'People know it works before they start.'))}</section>
<section id="admin"><div class="q"><span class="b">Q2</span><h2>What should an admin see at the end that other people don’t?</h2></div>
<form data-lavish-question="Q2"><input class="txt" type="text" name="t" placeholder="Your answer" aria-label="Your answer"><div class="go"><button type="submit">Use this answer</button><span class="state"></span></div></form></section>
${script}</body></html>`;

const designChip = (id: string, name: string, openComments: number, toAnswer: number) => ({
  id,
  name,
  openComments,
  toAnswer,
});

/** Design › Mock-ups with design review on: three rows carry design chips (open comments, answers waiting, none). */
const withChips = (
  feature: DesignMockupFeatureDto,
  designs: DesignMockupFeatureDto['designs'],
): DesignMockupFeatureDto => ({ ...feature, designs, designCount: designs?.length ?? 0 });

const [first, second, third, ...rest] = mockupFeatures;
export const reviewMockupsList: DesignMockupsDto = {
  features: [
    withChips(first!, [
      designChip('d1', 'setup-choices.html', 2, 3),
      designChip('d2', 'setup-wizard-with-a-rather-long-file-name-for-wrapping.html', 0, 0),
    ]),
    withChips(second!, [designChip('d3', 'languages.html', 1, 0)]),
    withChips(third!, []),
    ...rest.map((feature) => withChips(feature, [])),
  ],
  counts: { all: 20, proposed: 2, inProgress: 1, shipped: 16, dropped: 1 },
};
