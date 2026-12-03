/*
 * SHIP-2459 first-time help: the project note and the section welcomes (decisions D4–D15 in ../ship-2459-welcome.md).
 * Loaded by shared.js when the URL has ?pnote or ?swel. Not built yet.
 *   ?pnote=card    the project note: a card bottom-right on whichever project page you land on first (D4, D5)
 *   ?pnote=first   your first project ever: the Welcome to ShipLean dialog's last panel is the project note (D6)
 *   ?pnote=setup   the project's creator: a setup checklist and agent prompts instead (D7; use with backlog.html?empty)
 *   ?pnote=info    the ⓘ on the project button that reopens it, with its tooltip (D8)
 *   ?swel=sprints|retros|inspection|ways|settings   a section welcome, the first time you open that section (D11–D15)
 * ?me=lee is Lee Brennan, added to SHIP on 22 Oct and opening it for the first time. Under 900px the card is a
 * bottom sheet (D10).
 */
(() => {
  const params = new URLSearchParams(location.search);
  const v = params.get('pnote'); const sw = params.get('swel');
  const run = () => {
    const { people, sprints, items, projects, PROJECT, ME, av, esc, instance, toast } = window.SL;
    const proj = projects.find(p => p.key === PROJECT);
    const cur = sprints.find(s => s.status === 'current');
    const next = sprints.find(s => s.status === 'future');
    const mine = items.filter(i => i.assignee === ME && !['Closed', 'Removed'].includes(i.state));
    const free = items.filter(i => !i.assignee && i.sprint === cur.id && !['Closed', 'Removed'].includes(i.state));
    const freeNext = items.filter(i => !i.assignee && i.sprint === next.id);
    const team = ['priya', 'tom', 'mei', 'sam', 'ana'];
    const admins = ['priya', 'tom'];
    const plural = (n, w) => `${n} ${w}${n === 1 ? '' : 's'}`;
    const sm = p => av(p);

    const addedLine = () => `${sm('priya')} Priya Shah added you on 22 Oct · Member`;
    const facts = () => `<dl class="pn-facts">
        <dt>Now</dt><dd><b>${cur.name}</b><span class="muted">${cur.start}–${cur.end}</span><span class="chip accent">5 days left</span><span class="pn-sub">Goal: ${esc(cur.goal)}</span></dd>
        <dt>Your work</dt><dd>${mine.length ? `<b>${plural(mine.length, 'item')}</b> assigned to you` : `<span>Nothing assigned to you yet</span><span class="pn-sub">${free.length ? plural(free.length, 'item') + ` in ${cur.name} ${free.length === 1 ? 'has' : 'have'} no owner` : `${plural(freeNext.length, 'item')} in ${next.name} ${freeNext.length === 1 ? 'has' : 'have'} no owner`}</span>`}</dd>
        <dt>Team</dt><dd><span class="avs">${team.map(sm).join('')}</span><span class="muted">${team.length} people and you</span><span class="pn-sub">Admins: ${admins.map(a => people[a].name).join(', ')}</span></dd>
        <dt>For agents</dt><dd>Project key <code>${PROJECT}</code><button class="btn ghost copy" type="button" data-copy>Copy</button><span class="pn-sub">Connect at <code>${instance.baseUrl}/mcp</code>, then tell your agent to work in ${PROJECT}.</span></dd>
      </dl>`;
    const start = () => `<div class="pn-start"><span class="overline" style="margin-bottom:2px">Start here</span>
        <a href="taskboard.html"><span class="ic">◷</span><span><b>${cur.name} taskboard</b><small>this sprint's work</small></span><span class="go">→</span></a>
        <a href="backlog.html"><span class="ic">☰</span><span><b>Stories backlog</b><small>what's next</small></span><span class="go">→</span></a>
        <a href="prompts.html"><span class="ic">✎</span><span><b>Ways of working</b><small>how the team and its agents work</small></span><span class="go">→</span></a>
      </div>`;
    const where = `<span class="muted">Reopen it with ⓘ next to the project name</span>`;

    const close = el => { el.remove(); document.querySelector('.pn-scrim')?.remove(); toast?.(`You won't see this again in ${PROJECT}. It's in your account menu.`); };
    const wire = el => {
      el.querySelectorAll('[data-close]').forEach(b => b.addEventListener('click', () => close(el)));
      el.querySelectorAll('[data-copy]').forEach(b => b.addEventListener('click', () => { b.textContent = 'Copied'; }));
      return el;
    };
    const mount = html => { const t = document.createElement('template'); t.innerHTML = html.trim(); const el = t.content.firstElementChild; document.body.append(el); return wire(el); };
    const phone = () => matchMedia('(max-width: 900px)').matches;

    const card = () => {
      if (phone()) document.body.insertAdjacentHTML('beforeend', '<div class="pn-scrim"></div>');
      return mount(`<section class="pn" role="dialog" aria-modal="false" aria-labelledby="pnTitle">
        <header><span class="pkey">${proj.key}</span><div><h2 id="pnTitle">Welcome to ${esc(proj.name)}</h2><p>${addedLine()}</p></div><button class="ib" type="button" aria-label="Close" data-close>✕</button></header>
        <div class="pn-body">${facts()}${start()}</div>
        <footer>${where}<button class="btn primary" type="button" data-close>Got it</button></footer>
      </section>`);
    };

    if (v === 'card') card();



    if (v === 'first') {
      const steps = ['Welcome', 'Find your way', 'Connect your agent', `Start in ${proj.name}`];
      mount(`<div class="backdrop pn-dlg"><div class="dialog" role="dialog" aria-modal="true" aria-labelledby="pnTitle" style="--dialog-width:620px">
        <header><span class="logo" style="display:flex;align-items:center;gap:7px;font-weight:700"><i style="width:14px;height:14px;border-radius:4px;background:var(--color-accent);display:inline-block"></i></span><div style="flex:1"><h2 id="pnTitle">Welcome to ShipLean</h2><p>Where work lives from idea to delivery, for people and their coding agents.</p></div><button class="ib" type="button" aria-label="Close" data-close>✕</button></header>
        <div style="padding:10px 0 0">${'<div class="wl-steps">' + steps.map((s, i) => `${i ? '<span class="sep"></span>' : ''}<span class="${i < 3 ? 'done' : 'on'}"><i>${i < 3 ? '✓' : 4}</i>${esc(s)}</span>`).join('') + '</div>'}</div>
        <div class="body">
          <div style="display:flex;gap:8px;align-items:center"><span class="pkey">${proj.key}</span><b style="font-size:var(--text-md)">${esc(proj.name)}</b><span class="muted xs">${addedLine()}</span></div>
          <div class="pn-two"><div>${facts()}</div>${start()}</div></div>
        <footer><button class="btn" type="button">Back</button><span class="muted xs" style="flex:1">4 of 4</span><button class="btn primary" type="button" data-close>Get started</button></footer>
      </div></div>`);
    }

    if (v === 'setup') {
      // The creator lands on the empty Stories backlog (New project → backlog.html?empty). The project has 1 member.
      document.querySelector('.proj-btn .nm span') && (document.querySelector('.proj-btn .nm span').textContent = '1 member');
      const rows = [
        [true, 'Create the project', `Key <code>${PROJECT}</code>, Sprint 1 starts Mon 26 Oct`, ''],
        [false, 'Add your team', 'Only you so far', '<a class="btn" href="settings.html#members">Members</a>'],
        [false, 'Add the first Feature', 'Or bring your backlog over from Jira', '<a class="btn" href="features.html">Add</a>'],
        [false, 'Connect an agent', `Project key <code>${PROJECT}</code> · <code>${instance.baseUrl}/mcp</code>`, '<button class="btn" type="button" data-copy>Copy URL</button>'],
      ];
      const done = rows.filter(r => r[0]).length;
      mount(`<section class="pn" role="dialog" aria-modal="false" aria-labelledby="pnTitle">
        <header><span class="pkey">${proj.key}</span><div><h2 id="pnTitle">Set up ${esc(proj.name)}</h2><p>You created this project, so you're its admin.</p></div><button class="ib" type="button" aria-label="Close" data-close>✕</button></header>
        <div class="pn-body"><div class="pn-prog"><span>${done} of ${rows.length} done</span><i><b style="width:${done / rows.length * 100}%"></b></i></div>
          <ul class="pn-check">${rows.map(([d, t, s, a]) => `<li class="${d ? 'done' : ''}"><span class="box">${d ? '✓' : ''}</span><span><b>${t}</b><small>${s}</small></span>${d ? '' : a}</li>`).join('')}</ul>
          <div class="pn-try"><span class="overline">Then try these with your agent</span>
            ${[['Plan it', `Planning and breakdown ${instance.baseUrl}/p/${PROJECT}/items/${PROJECT}-1`, 'Plans the Feature and breaks it into stories and tasks in ShipLean'],
               ['Build it', `Do this ${instance.baseUrl}/p/${PROJECT}/items/${PROJECT}-1, and use Sonnet for sub-agents`, 'An agent runs the plan: it picks up the tasks, reports commits and logs retros']]
              .map(([h, cmd, d]) => `<div class="cmd"><div class="cmd-h"><b>${h}</b><button class="btn ghost copy" type="button" data-copy>Copy</button></div><code>${esc(cmd)}</code><small>${d}</small></div>`).join('')}
            <small class="muted">Uses your newest Feature's link once you have one.</small></div></div>
        <footer><span class="muted">Ticks update as you go. Reopen it with ⓘ next to the project name</span><button class="btn primary" type="button" data-close>Got it</button></footer>
      </section>`);
    }


    // Section welcomes: the first time you open Sprints, Retrospectives, Inspection, Ways of working or Settings.
    // Once per user (not per project): they explain the area, not the project. Reopen with ? in the top bar.
    const SECTIONS = {
      sprints: ['◷', 'Sprints', 'A sprint is a fixed stretch of work with a goal. You plan it on the Backlog, run it on the Taskboard, and close it with a Retro and a Demo.', [
        ['Backlog', 'sprint-backlog.html', 'The sprint\'s stories, the burndown, and what\'s ready to pick up'],
        ['Capacity', 'capacity.html', 'The days each person has, which sets the forecast'],
        ['Taskboard', 'taskboard.html', 'Tasks by state. Moving an unstarted one assigns it to you'],
        ['Retro · Demo', 'sprint-retro.html', 'When the sprint ends: what to change, and what shipped']],
        [`Plan ${next.name} for ${PROJECT} from the top of the backlog`, `How is ${cur.name} going?`]],
      retros: ['↺', 'Retrospectives', 'People and agents log a retro whenever they stop work on an item: what happened and what got in the way. This is where those points add up.', [
        ['Search', 'retros.html', 'Every point, filtered by sprint, theme or who wrote it'],
        ['Features', 'retros-features.html', 'All of a Feature\'s retros in one place'],
        ['Insights', 'retro-insights.html', 'Themes that keep coming back, their action items, and whether those helped']],
        [`Analyse ${PROJECT}'s retro points from the last 3 sprints and propose action items`, 'Log a retrospective for the work you just finished']],
      inspection: ['◔', 'Inspection', 'How the team is going: how long work takes, how many bugs get out, and what the agents cost. Every number drills down to the work behind it.', [
        ['Overview', 'inspection.html', 'The three numbers, period by period'],
        ['Lead time', 'inspection.html?view=leadtime', 'From the start of work to the last commit, by Feature or by who did it'],
        ['Quality', 'inspection.html?view=quality', 'Bugs that escaped, and the Feature that caused each one'],
        ['Cost', 'inspection.html?view=cost', 'Agent tokens per Feature and task']],
        ['Why was lead time longer in Sprint 23?', 'Which Features cost the most tokens this quarter?']],
      ways: ['✎', 'Ways of working', 'The prompts this project\'s agents follow at each stage: planning, breakdown, building and review. Change one here and every agent gets the new version next time.', [
        ['Stages', 'prompts.html', 'Idea to review, with a prompt or two for each stage'],
        ['Versions', 'prompts.html?state=history', 'Every save is a version, and you can switch back at any time'],
        ['Assembled', 'prompts.html?state=assembled', 'Exactly what an agent receives: the built-in text plus your project\'s additions']],
        [`Show me ${PROJECT}'s ways of working for code review`, `Add to ${PROJECT}'s review prompt: run the analyzers before approving`]],
      settings: ['⚙', 'Project settings', `Everything set for ${proj.name} as a whole. Admins change it; members see it read-only.`, [
        ['General', 'settings.html?tab=general', 'Name, description, the key and working days'],
        ['States', 'settings.html?tab=states', 'The states each type moves through, and their categories'],
        ['Members', 'settings.html?tab=members', 'Who\'s in the project and who\'s an admin'],
        ['Sprints', 'settings.html?tab=sprints', 'Sprint length and the window the forecast uses'],
        ['Integrations', 'settings.html?tab=integrations', 'Jira, the agent environment, demos and YouTube']],
        null],
    };
    if (sw && SECTIONS[sw]) {
      const [ic, name, lede, rows, asks] = SECTIONS[sw];
      const bar = document.querySelector('.shell-main .appbar');
      const live = bar && [...bar.children].pop();
      live?.insertAdjacentHTML('beforebegin', `<button class="shelp hot" type="button" title="About ${esc(name)}" aria-label="About ${esc(name)}">?</button>`);
      if (phone()) document.body.insertAdjacentHTML('beforeend', '<div class="pn-scrim"></div>');
      mount(`<section class="pn sw" role="dialog" aria-modal="false" aria-labelledby="swTitle">
        <header><span class="sic" aria-hidden="true">${ic}</span><div><h2 id="swTitle">${esc(name)}</h2><p>New to you · a 30-second guide</p></div><button class="ib" type="button" aria-label="Close" data-close>✕</button></header>
        <div class="pn-body"><p class="lede">${esc(lede)}</p>
          <div class="sw-rows">${rows.map(([t, href, d]) => `<a href="${href}"><b>${t}</b><span>${esc(d)}</span></a>`).join('')}</div>
          ${asks ? `<div class="ask"><span class="overline">Ask your agent</span>${asks.map(a => `<div><code>${esc(a)}</code><button class="btn ghost copy" type="button" data-copy>Copy</button></div>`).join('')}</div>`
            : `<div class="ask"><span class="overline">Need a change?</span><span class="sm">Ask an admin: ${admins.map(a => `${sm(a)} ${people[a].name}`).join(', ')}</span></div>`}
        </div>
        <footer><span class="muted">Reopen it with ? in the top bar</span><button class="btn primary" type="button" data-close>Got it</button></footer>
      </section>`);
    }
  };
  addEventListener('load', () => setTimeout(run, 60));
})();
