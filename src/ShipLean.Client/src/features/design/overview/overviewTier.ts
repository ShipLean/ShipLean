import type { DesignTierDto } from '@shiplean/core/api/design';

// The tier to show: the one `?tier=` names, else the first that isn't complete (the last when all are).
export function chosenTier(tiers: DesignTierDto[], param: string | null): DesignTierDto {
  const named = tiers.find((tier) => tier.id === param);
  if (named !== undefined) return named;
  return tiers.find((tier) => tier.passed < tier.checks.length) ?? tiers[tiers.length - 1];
}
