import type { TokenEstimateDto } from '@shiplean/core/api/estimates';

/** One estimate per row of the SHIP-177 C5 table, for component tests. */
export const TOKEN_SAMPLES = {
  own: { own: 600_000, childSum: null, left: 600_000, unestimated: 0, sumOver: false },
  // Own on a Task over 100,000.
  largeTask: { own: 120_000, childSum: null, left: 120_000, unestimated: 0, sumOver: false },
  ownAndSum: { own: 600_000, childSum: 750_000, left: 600_000, unestimated: 0, sumOver: false },
  sumOnly: { own: null, childSum: 590_000, left: 310_000, unestimated: 1, sumOver: false },
  none: { own: null, childSum: null, left: 0, unestimated: 0, sumOver: false },
} satisfies Record<string, TokenEstimateDto>;

/** A row or card as a token project sends it: the estimate, and no points. */
export function withTokens<
  T extends { points: number | null; childPoints: number | null; sumWarn: boolean },
>(item: T, tokens: TokenEstimateDto) {
  return { ...item, points: null, childPoints: null, sumWarn: false, tokens };
}
