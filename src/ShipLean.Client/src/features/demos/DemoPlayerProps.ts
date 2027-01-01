import type { ReactNode } from 'react';
import type { SprintDemoVideoDto, SprintDemoYouTubeDto } from '@shiplean/core/api/demos';
import type { DemoPlayerHandle } from './DemoPlayerHandle';

export interface DemoPlayerProps {
  video: SprintDemoVideoDto | null;
  youTube: SprintDemoYouTubeDto;
  // What the demo is of, for the embed's accessible name.
  title: string;
  player: DemoPlayerHandle;
  notice?: ReactNode;
}
