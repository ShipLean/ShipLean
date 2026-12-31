import type { SprintDemoDto } from '@shiplean/core/api/demos';
import type { DemoPlayerHandle } from './DemoPlayerHandle';

/** The props of the sprint Demo tab's own parts. The pieces a Feature's demo shares take plain props. */
export interface DemoProps {
  demo: SprintDemoDto;
  player: DemoPlayerHandle;
}
