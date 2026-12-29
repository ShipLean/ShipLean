import type { TokenEstimateDto, TokenTotalDto } from '@shiplean/core/api/estimates';
import type { BacklogViewDto } from '@shiplean/core/api/views';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { planningView } from '../ct/fixtures';

const own = (value: number): TokenEstimateDto => ({
  ...TOKEN_SAMPLES.own,
  own: value,
  left: value,
});

// SHIP-170 has its own estimate and a sum under it, SHIP-171 only a sum with a part missing, SHIP-172 none, nor under it.
const ROW_TOKENS: Record<string, TokenEstimateDto> = {
  'SHIP-160': own(310_000),
  'SHIP-158': own(185_000),
  'SHIP-170': { ...own(60_000), childSum: 40_000 },
  'SHIP-171': { ...TOKEN_SAMPLES.sumOnly, childSum: 45_000, left: 45_000, unestimated: 1 },
  'SHIP-172': { ...TOKEN_SAMPLES.none, unestimated: 3 },
};

const total = (value: number, unestimated = 0): TokenTotalDto => ({
  total: value,
  left: value,
  unestimated,
});

export const SECTION_TOTALS: Record<string, TokenTotalDto> = {
  sp24: total(310_000),
  sp25: total(185_000),
  sp26: total(0),
  backlog: total(105_000, 4),
};

/** planningView() as a token project reads it: every section and row has tokens, and no points or capacity. */
export function tokenPlanningView(totals = SECTION_TOTALS): BacklogViewDto {
  const view = planningView();
  return {
    ...view,
    sections: view.sections.map((section) => ({
      ...section,
      points: 0,
      capacity: null,
      tokens: totals[section.id],
      rows: section.rows.map((row) => withTokens(row, ROW_TOKENS[row.key])),
    })),
  };
}
