import type { LinkType } from '@shiplean/core/api/persisted';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';

export const MEETING_TYPE = 'meeting' satisfies WorkItemTypeId;

export const linkTypeLabels: Record<LinkType, string> = {
  predecessor: 'Predecessor',
  successor: 'Successor',
  blockedBy: 'Blocked by',
  related: 'Related',
  duplicate: 'Duplicate',
  url: 'External URL',
  causedBy: 'Caused by',
};

const WEB_URL = /^https?:\/\/[^\s/]+\.[^\s]+$/;

/** Whether the text is a full http(s) address, the only kind a link may carry. */
export const isWebUrl = (text: string): boolean => WEB_URL.test(text);
