import { createContext, useCallback, useContext, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import type { DesignReviewDto, DesignVersionDto } from '@shiplean/core/api/designReview';
import type { ReviewTab } from './reviewTabs';
import type { ChoiceMessage, FrameRect, ParentMessage, PickedMessage } from './frame/frameMessages';

/** An answer picked in the design that waits for Confirm. */
export interface PendingChoice {
  q: string | null;
  value: string;
  label: string;
}

const keyOf = (choice: { q: string | null; value: string }) => choice.q ?? `~${choice.value}`;

/** The picks that still wait: those for asks now settled are dropped (the page shows them locked). Unnamed questions are kept. */
export function livePending(
  pending: readonly PendingChoice[],
  asks: DesignReviewDto['asks'],
): PendingChoice[] {
  return pending.filter((choice) => {
    const ask = asks.find((candidate) => candidate.ref === choice.q);
    return ask === undefined || ask.settledLabel === null;
  });
}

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
  /** True from a new document until its first `rect` (or a pick): the tracked rect is stale, so no card shows "gone" yet. */
  awaitingRect: boolean;
  setAwaitingRect: (waiting: boolean) => void;
  setTrackedRect: (rect: FrameRect | null) => void;
  /** True once the frame reports the selected comment's part gone (a null rect for its track): a resolved comment's thread then opens in the list. */
  selectedGone: boolean;
  setSelectedGone: (gone: boolean) => void;
  /** Answers picked in the design and not confirmed yet: the newest per question wins; a choice naming no ask is keyed by its value. */
  pending: readonly PendingChoice[];
  addChoice: (choice: ChoiceMessage) => void;
  /** Drops the pick for this choice's question, but only while it still holds `value` (a newer pick survives). */
  removeChoice: (choice: { q: string | null }, value: string) => void;
  /** Click-to-comment on or off. */
  mode: boolean;
  setMode: (on: boolean) => void;
  /** Read by VersionGate: a comment is being written, or an answer waits for Confirm. */
  writing: boolean;
  setWriting: (writing: boolean) => void;
  /** The half-written comment on the picked part. It lives here, not in the card, so it survives the card unmounting (a choice on a phone switches sheets; the part leaving the page hides the card). Setting it also sets `writing`. */
  draft: string;
  setDraft: (text: string) => void;
  /** How many answers wait for Confirm (picks for asks now settled don't count); the Answers tab shows it in the warn tone. */
  pendingAnswers: number;
  /** True while any answer waits for Confirm (derived from pending). */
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
  /** The version the frame shows now, with its label and uploader. The header reads it; the version gate moves it when a new version swaps in. */
  shownDesign: DesignVersionDto;
  setShownDesign: (design: DesignVersionDto) => void;
  /** Shorthand for shownDesign.version. */
  shownVersion: number;
  /** The visible banner slot (under the panel header, or at the top of an open sheet); the version gate portals its banner into it. */
  bannerSlot: HTMLElement | null;
  setBannerSlot: (element: HTMLElement | null) => void;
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
  const [awaitingRect, setAwaitingRect] = useState(true);
  const [selectedGone, setSelectedGone] = useState(false);
  const [pending, setPending] = useState<readonly PendingChoice[]>([]);
  const addChoice = useCallback((choice: ChoiceMessage) => {
    const next = { q: choice.q, value: choice.value, label: choice.label };
    setPending((items) => [...items.filter((item) => keyOf(item) !== keyOf(next)), next]);
  }, []);
  const removeChoice = useCallback((choice: { q: string | null }, value: string) => {
    setPending((items) =>
      items.filter(
        (item) => !(keyOf(item) === keyOf({ q: choice.q, value }) && item.value === value),
      ),
    );
  }, []);
  const [mode, setMode] = useState(true);
  const [writing, setWriting] = useState(false);
  const [draft, setDraftText] = useState('');
  const setDraft = useCallback((text: string) => {
    setDraftText(text);
    setWriting(text.trim() !== '');
  }, []);
  const pendingAnswers = useMemo(
    () => livePending(pending, review.asks).length,
    [pending, review.asks],
  );
  const [tab, setTab] = useState<ReviewTab>(initialSelectedId === null ? 'answers' : 'comments');
  const [sheet, setSheet] = useState<ReviewTab | null>(
    initialSelectedId === null ? null : 'comments',
  );
  const [frameReady, setFrameReady] = useState(0);
  const bumpFrameReady = useCallback(() => setFrameReady((count) => count + 1), []);
  const [shownDesign, setShownDesign] = useState(review.design);
  const [bannerSlot, setBannerSlot] = useState<HTMLElement | null>(null);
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
      awaitingRect,
      setAwaitingRect,
      selectedGone,
      setSelectedGone,
      pending,
      addChoice,
      removeChoice,
      mode,
      setMode,
      writing,
      setWriting,
      draft,
      setDraft,
      pendingAnswers,
      pendingAnswer: pendingAnswers > 0,
      tab,
      setTab,
      sheet,
      setSheet,
      frameReady,
      bumpFrameReady,
      shownDesign,
      setShownDesign,
      shownVersion: shownDesign.version,
      bannerSlot,
      setBannerSlot,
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
      awaitingRect,
      selectedGone,
      pending,
      addChoice,
      removeChoice,
      mode,
      writing,
      draft,
      setDraft,
      pendingAnswers,
      tab,
      sheet,
      frameReady,
      bumpFrameReady,
      shownDesign,
      bannerSlot,
      lastScroll,
      missingIds,
      send,
      registerSend,
      remint,
    ],
  );
  return <ReviewContext.Provider value={value}>{children}</ReviewContext.Provider>;
}
