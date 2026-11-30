import type { ReactNode } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { meetingsTestIds } from '../testIds';

export interface MeetingSummaryProps {
  project: ProjectDto;
  meetingKey: string;
  // The summary editor (MeetingSummaryEditor): rendered unconditionally below the summary text. It owns its own Edit
  // button and open state.
  editor: ReactNode;
}

// TODO: replaced by the c2a task with the rendered summary text.
export function MeetingSummary({ editor }: MeetingSummaryProps) {
  return <div data-testid={meetingsTestIds.slotMeetingSummary}>{editor}</div>;
}
