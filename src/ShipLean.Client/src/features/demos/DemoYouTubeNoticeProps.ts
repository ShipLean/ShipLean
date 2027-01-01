import type { SprintDemoYouTubeDto } from '@shiplean/core/api/demos';

export interface DemoYouTubeNoticeProps {
  youTube: SprintDemoYouTubeDto;
  canRetry: boolean;
  retrying: boolean;
  onRetry: () => void;
}
