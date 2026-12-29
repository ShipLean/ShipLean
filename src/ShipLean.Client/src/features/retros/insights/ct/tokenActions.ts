import type { RetroInsightsDto } from '@shiplean/core/api/retros';
import { TOKEN_SAMPLES } from '../../../../components/estimate/ct/tokenSamples';
import { retroInsights } from '../../ct/retroFixtures';

// Three open action items as a token project sends them: an own estimate, a sum with one missing, and none (CT only).
const samples = [TOKEN_SAMPLES.own, TOKEN_SAMPLES.sumOnly, TOKEN_SAMPLES.none];
const openItem = retroInsights.actionItems[0];

const rows = samples.map((tokens, index) => ({
  ...openItem,
  action: {
    ...openItem.action,
    workItemId: `token-action-${index}`,
    key: `SHIP-90${index}`,
    points: null,
  },
  tokens,
}));

export const tokenActions: RetroInsightsDto = { ...retroInsights, actionItems: rows };

/** The same, with titles that wrap and the widest estimate: an own number over its children's sum. */
export const tokenLongTitles: RetroInsightsDto = {
  ...retroInsights,
  actionItems: rows.map((row, index) => ({
    ...row,
    action: {
      ...row.action,
      key: `SHIP-9000${index}`,
      title:
        'Agree the contracts for every screen before the work starts, and write down who owns each one so that nobody waits',
    },
    tokens: index === 0 ? TOKEN_SAMPLES.ownAndSum : row.tokens,
  })),
};
