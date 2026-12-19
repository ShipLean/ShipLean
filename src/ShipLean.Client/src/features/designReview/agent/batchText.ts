import type { DesignBatchDto } from '@shiplean/core/api/designReview';

const STATE_LABELS: Record<DesignBatchDto['state'], string> = {
  sending: 'Sending',
  working: 'With the agent',
  returned: 'Returned',
  refused: 'Refused',
  failed: 'Failed',
};

// A batch's state as a person reads it. A working batch whose upload already arrived reads "version returned" before it reads Returned.
export function batchStateLabel(batch: DesignBatchDto): string {
  if (batch.state === 'working' && batch.returnedVersion !== null) return 'Version returned';
  return STATE_LABELS[batch.state];
}

export const plural = (count: number, one: string, many: string) =>
  `${String(count)} ${count === 1 ? one : many}`;
