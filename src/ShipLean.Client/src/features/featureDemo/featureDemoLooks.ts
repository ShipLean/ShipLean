import type { FeatureDemoStatus } from '@shiplean/core/api/featureDemos';
import type { DemoBandLook } from '../demos/DemoStatusBandProps';

export const FEATURE_DEMO_LOOKS: Record<FeatureDemoStatus, DemoBandLook> = {
  notFinished: { chip: 'Not finished', tone: 'accent', edge: 'border-l-notice' },
  none: { chip: 'No demo yet', tone: 'accent', edge: 'border-l-notice' },
  requested: { chip: 'Requested', tone: 'accent', edge: 'border-l-notice' },
  working: { chip: 'Working', tone: 'accent', edge: 'border-l-notice' },
  ready: { chip: 'Ready', tone: 'ok', edge: 'border-l-good' },
  failed: { chip: 'Failed', tone: 'danger', edge: 'border-l-alert' },
  blocked: { chip: 'Blocked', tone: 'warn', edge: 'border-l-caution' },
};
