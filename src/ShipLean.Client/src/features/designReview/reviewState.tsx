import { createContext, useCallback, useContext, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import type { DesignReviewDto } from '@shiplean/core/api/designReview';
import type { ReviewTab } from './reviewTabs';
import type { ChoiceMessage, FrameRect, ParentMessage, PickedMessage } from './frame/frameMessages';

// What the review page's parts share (SHIP-2551). The lanes read it with useReview(); nothing here is stored.
export interface ReviewState {
  projectId: string;
  itemKey: string;
  /** The read: asks, answers, comments, agent. */
  review: DesignReviewDto;
  /** The comment selected in the panel or by a click on its pin. */
  selectedId: string | null;
  setSelectedId: (id: string | null) => void;
  /** The part the person last clicked or selected in the design, until its card is closed. */
  pick: PickedMessage | null;
  setPick: (pick: PickedMessage | null) => void;
  /** Where the tracked part is now (key `pick` while a card is open), in the frame's CSS pixels. */
  trackedRect: FrameRect | null;
  setTrackedRect: (rect: FrameRect | null) => void;
  /** The last choice the design reported (a form was submitted); B3 turns it into a pending answer. */
  lastChoice: ChoiceMessage | null;
  setLastChoice: (choice: ChoiceMessage | null) => void;
  /** Click-to-comment on or off. */
  mode: boolean;
  setMode: (on: boolean) => void;
  /** Read by VersionGate: a comment is being written, or an answer waits for Confirm. */
  writing: boolean;
  setWriting: (writing: boolean) => void;
  /** How many answers wait for Confirm; the Answers tab shows it in the warn tone. */
  pendingAnswers: number;
  setPendingAnswers: (count: number) => void;
  /** True while any answer waits for Confirm (derived from pendingAnswers). */
  pendingAnswer: boolean;
  /** The panel's active tab (desktop). A pick or a pin in the design switches it to Comments. */
  tab: ReviewTab;
  setTab: (tab: ReviewTab) => void;
  /** The open sheet on a phone, or null. */
  sheet: ReviewTab | null;
  setSheet: (sheet: ReviewTab | null) => void;
  /** Counts the frame's `ready` messages; a change means the current document is ready for messages. */
  frameReady: number;
  bumpFrameReady: () => void;
  /** The version the frame shows now. The header reads it; the version gate moves it when a new version swaps in. */
  shownVersion: number;
  setShownVersion: (version: number) => void;
  /** The frame's last scroll offset, so a new version can keep the place. */
  lastScroll: number;
  setLastScroll: (y: number) => void;
  /** Comment ids whose anchors the frame couldn't find in this version (outdated). */
  missingIds: string[];
  setMissingIds: (ids: string[]) => void;
  /** Sends a message to the frame; does nothing until it is ready. */
  send: (message: ParentMessage) => void;
  /** Used by ReviewFrame only. */
  registerSend: (send: ((message: ParentMessage) => void) | null) => void;
  /** Mints the frame's base URL again for the same open (reopen=true): a new version, an expired token. */
  remint: () => void;
}

const ReviewContext = createContext<ReviewState | null>(null);

export function useReview(): ReviewState {
  const value = useContext(ReviewContext);
  if (value === null) throw new Error('useReview needs a ReviewProvider');
  return value;
}

export function ReviewProvider({
  projectId,
  itemKey,
  review,
  remint,
  initialSelectedId = null,
  children,
}: {
  projectId: string;
  itemKey: string;
  review: DesignReviewDto;
  remint: () => void;
  initialSelectedId?: string | null;
  children: ReactNode;
}) {
  const [selectedId, setSelectedId] = useState<string | null>(initialSelectedId);
  const [pick, setPick] = useState<PickedMessage | null>(null);
  const [trackedRect, setTrackedRect] = useState<FrameRect | null>(null);
  const [lastChoice, setLastChoice] = useState<ChoiceMessage | null>(null);
  const [mode, setMode] = useState(true);
  const [writing, setWriting] = useState(false);
  const [pendingAnswers, setPendingAnswers] = useState(0);
  const [tab, setTab] = useState<ReviewTab>('answers');
  const [sheet, setSheet] = useState<ReviewTab | null>(null);
  const [frameReady, setFrameReady] = useState(0);
  const bumpFrameReady = useCallback(() => setFrameReady((count) => count + 1), []);
  const [shownVersion, setShownVersion] = useState(review.design.version);
  const [lastScroll, setLastScroll] = useState(0);
  const [missingIds, setMissingIds] = useState<string[]>([]);
  const sender = useRef<((message: ParentMessage) => void) | null>(null);
  const send = useCallback((message: ParentMessage) => sender.current?.(message), []);
  const registerSend = useCallback((next: ((message: ParentMessage) => void) | null) => {
    sender.current = next;
  }, []);

  const value = useMemo<ReviewState>(
    () => ({
      projectId,
      itemKey,
      review,
      selectedId,
      setSelectedId,
      pick,
      setPick,
      trackedRect,
      setTrackedRect,
      lastChoice,
      setLastChoice,
      mode,
      setMode,
      writing,
      setWriting,
      pendingAnswers,
      setPendingAnswers,
      pendingAnswer: pendingAnswers > 0,
      tab,
      setTab,
      sheet,
      setSheet,
      frameReady,
      bumpFrameReady,
      shownVersion,
      setShownVersion,
      lastScroll,
      setLastScroll,
      missingIds,
      setMissingIds,
      send,
      registerSend,
      remint,
    }),
    [
      projectId,
      itemKey,
      review,
      selectedId,
      pick,
      trackedRect,
      lastChoice,
      mode,
      writing,
      pendingAnswers,
      tab,
      sheet,
      frameReady,
      bumpFrameReady,
      shownVersion,
      lastScroll,
      missingIds,
      send,
      registerSend,
      remint,
    ],
  );
  return <ReviewContext.Provider value={value}>{children}</ReviewContext.Provider>;
}
