import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import {
  createDesignFrame,
  endDesignSession,
  fetchDesignReview,
  postDesignAnswer,
  postDesignComment,
  postDesignReply,
  reopenDesignComment,
  resolveDesignComment,
  sendDesignBatch,
  setDesignMark,
  type DesignAnswerRequest,
  type DesignBatchRequest,
  type DesignCommentRequest,
  type DesignReplyRequest,
  type DesignSessionEndRequest,
} from '@shiplean/core/api/designReview';
import { featureMockupsKey } from '../design/designQueries';

export const designReviewKey = (projectId: string, itemKey: string, name: string) =>
  ['design', projectId, 'review', itemKey, name] as const;

// Deliberately NOT under designReviewKey: invalidating the review read (an event, or any write) must not refetch the frame,
// because a refetch mints a new token and reloads the iframe. The frame re-mints only through `remint` (open, accepted swap).
// First element of the frame's query key, so a blanket invalidation can skip it.
export const designFrameKeyRoot = 'design-frame';
export const designFrameKey = (projectId: string, itemKey: string, name: string, mints: number) =>
  [designFrameKeyRoot, projectId, itemKey, name, mints] as const;

// The one read of the review page. A designReviewChanged event for this design invalidates it (useDesignReviewEvents).
export function useDesignReview(projectId: string, itemKey: string, name: string) {
  return useQuery({
    queryKey: designReviewKey(projectId, itemKey, name),
    queryFn: () => fetchDesignReview(projectId, itemKey, name),
  });
}

// The frame's base URL, minted per open (gcTime 0). `remint` mints again for the same open, sent as reopen=true so it isn't
// counted as another open.
export function useDesignFrame(projectId: string, itemKey: string, name: string) {
  const [mints, setMints] = useState(0);
  const query = useQuery({
    queryKey: designFrameKey(projectId, itemKey, name, mints),
    queryFn: () => createDesignFrame(projectId, itemKey, name, mints > 0),
    gcTime: 0,
    staleTime: Infinity,
    refetchOnWindowFocus: false,
    retry: false,
  });
  return { ...query, remint: () => setMints((count) => count + 1) };
}

// Each write refetches the read (this tab's own events never arrive, so it invalidates directly).
function useWrite<TVariables, TResult>(
  projectId: string,
  itemKey: string,
  name: string,
  write: (variables: TVariables) => Promise<TResult>,
) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: write,
    onSuccess: () =>
      client.invalidateQueries({ queryKey: designReviewKey(projectId, itemKey, name) }),
  });
}

export const useConfirmAnswer = (projectId: string, itemKey: string, name: string) =>
  useWrite(projectId, itemKey, name, (v: { workItemId: string; request: DesignAnswerRequest }) =>
    postDesignAnswer(v.workItemId, v.request),
  );

export const useAddComment = (projectId: string, itemKey: string, name: string) =>
  useWrite(projectId, itemKey, name, (v: { workItemId: string; request: DesignCommentRequest }) =>
    postDesignComment(v.workItemId, v.request),
  );

export const useReplyToComment = (projectId: string, itemKey: string, name: string) =>
  useWrite(
    projectId,
    itemKey,
    name,
    (v: { workItemId: string; commentId: string; request: DesignReplyRequest }) =>
      postDesignReply(v.workItemId, v.commentId, v.request),
  );

export const useResolveComment = (projectId: string, itemKey: string, name: string) =>
  useWrite(projectId, itemKey, name, (v: { workItemId: string; commentId: string }) =>
    resolveDesignComment(v.workItemId, v.commentId),
  );

export const useReopenComment = (projectId: string, itemKey: string, name: string) =>
  useWrite(projectId, itemKey, name, (v: { workItemId: string; commentId: string }) =>
    reopenDesignComment(v.workItemId, v.commentId),
  );

export const useSendBatch = (projectId: string, itemKey: string, name: string) =>
  useWrite(projectId, itemKey, name, (v: { workItemId: string; request: DesignBatchRequest }) =>
    sendDesignBatch(v.workItemId, v.request),
  );

export const useEndSession = (projectId: string, itemKey: string, name: string) =>
  useWrite(
    projectId,
    itemKey,
    name,
    (v: { workItemId: string; request: DesignSessionEndRequest }) =>
      endDesignSession(v.workItemId, v.request),
  );

// Marks or unmarks an HTML attachment as a design; the Feature's mock-ups list its designs, so it refetches.
export function useSetDesignMark(projectId: string, itemKey: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (v: { attachmentId: string; design: boolean }) =>
      setDesignMark(v.attachmentId, v.design),
    onSuccess: () => client.invalidateQueries({ queryKey: featureMockupsKey(projectId, itemKey) }),
  });
}
