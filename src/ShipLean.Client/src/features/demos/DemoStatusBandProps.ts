import type {
  DemoNoticeDto,
  SprintDemoAgentSaidDto,
  SprintDemoRunDto,
} from '@shiplean/core/api/demos';
import type { ChipTone } from '../../components/Chip';

export interface DemoBandLook {
  chip: string;
  tone: ChipTone;
  edge: string;
}

export interface DemoStatusBandProps {
  status: string;
  look: DemoBandLook;
  headline: string;
  detail: string | null;
  labels: string[];
  // Why Create is off. The detail or the labels are marked when they already say it; otherwise it gets a line after them,
  // unless the headline says it.
  reason: string | null;
  run: SprintDemoRunDto | null;
  // The agent's words as a block of their own.
  said: SprintDemoAgentSaidDto | null;
  working: boolean;
  create: { label: string; busy: boolean; onClick: () => void } | null;
  // A Create button that is drawn off; null when none is drawn.
  blockedLabel: string | null;
  createWarning: string | null;
  analyticsWarning: string | null;
  notices: DemoNoticeDto[];
}
