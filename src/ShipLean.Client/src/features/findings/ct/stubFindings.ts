import type { FindingsViewDto } from '@shiplean/core/api/findings';

// The page's view as SHIP-3260 K6 draws it.
export const findingsSample: FindingsViewDto = {
  appName: 'SlideWorks',
  periodLabel: 'Last 28 days, compared with the 28 before',
  installationsLabel: 'all 3 installations',
  activePeopleLabel: '84 active people',
  installation: null,
  empty: false,
  installations: [
    { name: 'prod.slideworks.app', label: 'prod.slideworks.app' },
    { name: 'slides.example.org', label: 'slides.example.org' },
    { name: 'decks.example.com', label: 'decks.example.com, new this week' },
  ],
  names: [
    {
      name: 'check_layout',
      source: 'mcp',
      sourceLabel: 'MCP tool',
      peopleLabel: '19 (23%)',
      peopleLongLabel: '19 people (23%)',
      usesLabel: '412',
      usesBeforeLabel: '301',
      changeLabel: '+37%',
    },
    {
      name: 'notes.edited',
      source: 'web',
      sourceLabel: 'Web',
      peopleLabel: '40 (48%)',
      peopleLongLabel: '40 people (48%)',
      usesLabel: '210',
      usesBeforeLabel: '205',
      changeLabel: '+2%',
    },
    {
      name: 'deck.created',
      source: 'web',
      sourceLabel: 'Web',
      peopleLabel: '47 (56%)',
      peopleLongLabel: '47 people (56%)',
      usesLabel: '140',
      usesBeforeLabel: '112',
      changeLabel: '+25%',
    },
    {
      name: 'create_deck',
      source: 'mcp',
      sourceLabel: 'MCP tool',
      peopleLabel: '14 (17%)',
      peopleLongLabel: '14 people (17%)',
      usesLabel: '96',
      usesBeforeLabel: '78',
      changeLabel: '+23%',
    },
    {
      name: 'deck.exported',
      source: 'web',
      sourceLabel: 'Web',
      peopleLabel: '31 (37%)',
      peopleLongLabel: '31 people (37%)',
      usesLabel: '88',
      usesBeforeLabel: '97',
      changeLabel: '−9%',
    },
    {
      name: 'set_notes',
      source: 'mcp',
      sourceLabel: 'MCP tool',
      peopleLabel: '9 (11%)',
      peopleLongLabel: '9 people (11%)',
      usesLabel: '61',
      usesBeforeLabel: '60',
      changeLabel: '+2%',
    },
    {
      name: 'poll.opened',
      source: 'web',
      sourceLabel: 'Web',
      peopleLabel: '11 (13%)',
      peopleLongLabel: '11 people (13%)',
      usesLabel: '34',
      usesBeforeLabel: '14',
      changeLabel: '+143%',
    },
    {
      name: 'open_poll',
      source: 'mcp',
      sourceLabel: 'MCP tool',
      peopleLabel: '3 (4%)',
      peopleLongLabel: '3 people (4%)',
      usesLabel: '6',
      usesBeforeLabel: '5',
      changeLabel: '+20%',
    },
  ],
  namesNote: null,
  agents: {
    totalLabel: '575 tool calls in the same 28 days',
    rows: [
      { name: 'Claude Code', label: '391 (68%)', barPercent: 100.0 },
      { name: 'Codex CLI', label: '132 (23%)', barPercent: 33.8 },
      { name: 'Cursor', label: '40 (7%)', barPercent: 10.2 },
      { name: 'Unknown', label: '12 (2%)', barPercent: 3.1 },
    ],
  },
};

interface Answerable {
  fulfill(options: { status: number; contentType: string; body: string }): Promise<void>;
  request(): { url(): string };
}

// The one thing the helper needs of a Playwright page (its own type is not importable here).
interface StubbablePage {
  route(url: RegExp, handler: (route: Answerable) => Promise<void>): Promise<unknown>;
}

// Answers the page's read with `view` and records the addresses asked for.
export async function stubFindings(page: StubbablePage, view: FindingsViewDto = findingsSample) {
  const requests: string[] = [];
  await page.route(/\/api\/projects\/[^/]+\/findings(\?.*)?$/, (route) => {
    requests.push(route.request().url());
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(view),
    });
  });
  return { requests };
}
