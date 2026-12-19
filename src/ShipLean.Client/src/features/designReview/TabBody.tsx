import type { ReviewTab } from './reviewTabs';
import { designReviewTestIds as ids } from './testIds';
import { AnswersTab } from './answers/AnswersTab';
import { AgentTab } from './agent/AgentTab';
import { CommentsTab } from './comments/CommentsTab';

const bodyIds: Record<ReviewTab, string> = {
  answers: ids.bodyAnswers,
  comments: ids.bodyComments,
  agent: ids.bodyAgent,
};

// One tab's body, in the panel and in a phone sheet.
export function TabBody({ tab }: { tab: ReviewTab }) {
  return (
    <div data-testid={bodyIds[tab]} role="tabpanel">
      {tab === 'answers' ? <AnswersTab /> : tab === 'comments' ? <CommentsTab /> : <AgentTab />}
    </div>
  );
}
