// The messages a design's review frame and the review panel exchange (C2). Every message is `{ sl: 1, type, ...fields }` sent with
// `postMessage(message, '*')`. The in-frame script (bridge.js) and the panel speak only this.
//
// Frame to parent: ready, choice, picked, rect, pins, pin, scroll. Parent to frame: answers, pins, track, goto, mode, clear.
// The parent never sends comment bodies, people's names, tokens or anything from outside the design into the frame.
import { DESIGN_REVIEW_LIMITS, type DesignAnchor } from '@shiplean/core/api/designReview';

/** The envelope version every message carries. */
export const FRAME_MESSAGE_VERSION = 1;

/** The most a serialised message may be (UTF-8 bytes of its JSON); a bigger one is dropped. */
export const FRAME_MESSAGE_MAX_BYTES = 16 * 1024;

/** Limits for the strings C2 doesn't take from C1: a choice's label and a part's tracking key and ids. */
export const FRAME_MESSAGE_LIMITS = {
  choiceLabel: DESIGN_REVIEW_LIMITS.choiceLabel,
  choiceValue: DESIGN_REVIEW_LIMITS.choiceValue,
  trackKey: DESIGN_REVIEW_LIMITS.name,
  commentId: 64,
  commentIds: DESIGN_REVIEW_LIMITS.batchItems,
} as const;

/** A box in the frame's CSS pixels. */
export interface FrameRect {
  x: number;
  y: number;
  w: number;
  h: number;
}

export interface ReadyMessage {
  sl: 1;
  type: 'ready';
}

/** A choice form was submitted, or the page called `window.lavish.queuePrompt`. `q` is the form's data-lavish-question, null for none. */
export interface ChoiceMessage {
  sl: 1;
  type: 'choice';
  q: string | null;
  value: string;
  label: string;
}

/** The person clicked a part or selected text, outside controls. */
export interface PickedMessage {
  sl: 1;
  type: 'picked';
  anchor: DesignAnchor;
  rect: FrameRect;
}

/** The tracked part moved, or `rect` is null when it isn't in this version. `vh` is the frame's viewport height. */
export interface RectMessage {
  sl: 1;
  type: 'rect';
  key: string;
  rect: FrameRect | null;
  vh: number;
}

/** After `pins`: which comment ids were placed and which anchors no longer match (outdated). */
export interface PinsReportMessage {
  sl: 1;
  type: 'pins';
  found: string[];
  missing: string[];
}

/** A pin was clicked. */
export interface PinMessage {
  sl: 1;
  type: 'pin';
  id: string;
}

/** The page scrolled (throttled), so a new version can keep the place. */
export interface ScrollMessage {
  sl: 1;
  type: 'scroll';
  y: number;
}

/** What the frame may send the parent. */
export type FrameMessage =
  | ReadyMessage
  | ChoiceMessage
  | PickedMessage
  | RectMessage
  | PinsReportMessage
  | PinMessage
  | ScrollMessage;

export type FrameMessageType = FrameMessage['type'];

/** What the parent may send the frame. `label` is the server's option text. */
export type ParentMessage =
  | {
      sl: 1;
      type: 'answers';
      answers: Record<string, { value: string; label: string; done: boolean }>;
    }
  | {
      sl: 1;
      type: 'pins';
      pins: { id: string; n: number; anchor: DesignAnchor; on: boolean }[];
    }
  | { sl: 1; type: 'track'; key: string; anchor: DesignAnchor }
  | { sl: 1; type: 'track'; key: null }
  | { sl: 1; type: 'goto'; anchor: DesignAnchor }
  | { sl: 1; type: 'goto'; y: number }
  | { sl: 1; type: 'mode'; on: boolean }
  | { sl: 1; type: 'clear' };

const encoder = new TextEncoder();

type Fields = Record<string, unknown>;

const isObject = (value: unknown): value is Fields =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

// Cuts to `limit` UTF-16 units, backing off one unit rather than leaving half a surrogate pair at the end.
const cut = (text: string, limit: number) => {
  if (text.length <= limit) return text;
  const last = text.charCodeAt(limit - 1);
  return text.slice(0, last >= 0xd800 && last <= 0xdbff ? limit - 1 : limit);
};

const isFiniteNumber = (value: unknown): value is number =>
  typeof value === 'number' && Number.isFinite(value);

const isOffset = (value: unknown): value is number =>
  typeof value === 'number' && Number.isInteger(value) && value >= 0;

function parseRect(value: unknown): FrameRect | null {
  if (!isObject(value)) return null;
  const { x, y, w, h } = value;
  if (!isFiniteNumber(x) || !isFiniteNumber(y) || !isFiniteNumber(w) || !isFiniteNumber(h)) {
    return null;
  }
  return { x, y, w, h };
}

function parseAnchor(value: unknown): DesignAnchor | null {
  if (!isObject(value)) return null;
  const { selector, name, textStart, textEnd, quote, snippet } = value;
  if (typeof selector !== 'string' || typeof quote !== 'string' || typeof snippet !== 'string') {
    return null;
  }
  if (name !== null && typeof name !== 'string') return null;
  if (textStart !== null && !isOffset(textStart)) return null;
  if (textEnd !== null && !isOffset(textEnd)) return null;
  return {
    selector: cut(selector, DESIGN_REVIEW_LIMITS.selector),
    name: name === null ? null : cut(name, DESIGN_REVIEW_LIMITS.name),
    textStart,
    textEnd,
    quote: cut(quote, DESIGN_REVIEW_LIMITS.quote),
    snippet: cut(snippet, DESIGN_REVIEW_LIMITS.snippet),
  };
}

function parseIds(value: unknown): string[] | null {
  if (!Array.isArray(value)) return null;
  const ids: string[] = [];
  for (const id of value.slice(0, FRAME_MESSAGE_LIMITS.commentIds)) {
    if (typeof id !== 'string') return null;
    ids.push(cut(id, FRAME_MESSAGE_LIMITS.commentId));
  }
  return ids;
}

function parseFields(type: string, data: Fields): FrameMessage | null {
  switch (type) {
    case 'ready':
      return { sl: 1, type };
    case 'choice': {
      const { q, value, label } = data;
      if ((q !== null && typeof q !== 'string') || typeof value !== 'string') return null;
      if (typeof label !== 'string') return null;
      return {
        sl: 1,
        type,
        q: q === null ? null : cut(q, DESIGN_REVIEW_LIMITS.choiceQuestion),
        value: cut(value, FRAME_MESSAGE_LIMITS.choiceValue),
        label: cut(label, FRAME_MESSAGE_LIMITS.choiceLabel),
      };
    }
    case 'picked': {
      const anchor = parseAnchor(data.anchor);
      const rect = parseRect(data.rect);
      return anchor && rect ? { sl: 1, type, anchor, rect } : null;
    }
    case 'rect': {
      const { key, vh } = data;
      if (typeof key !== 'string' || !isFiniteNumber(vh)) return null;
      if (data.rect === null) {
        return { sl: 1, type, key: cut(key, FRAME_MESSAGE_LIMITS.trackKey), rect: null, vh };
      }
      const rect = parseRect(data.rect);
      return rect ? { sl: 1, type, key: cut(key, FRAME_MESSAGE_LIMITS.trackKey), rect, vh } : null;
    }
    case 'pins': {
      const found = parseIds(data.found);
      const missing = parseIds(data.missing);
      return found && missing ? { sl: 1, type, found, missing } : null;
    }
    case 'pin':
      return typeof data.id === 'string'
        ? { sl: 1, type, id: cut(data.id, FRAME_MESSAGE_LIMITS.commentId) }
        : null;
    case 'scroll':
      return isFiniteNumber(data.y) ? { sl: 1, type, y: data.y } : null;
    default:
      return null;
  }
}

/**
 * Parses what a design frame sent, or returns null to drop it silently: not an object, `sl` not 1, an unknown type, a field of the wrong
 * type, or a message whose JSON is over 16 KB. Strings are cut to C1's limits (the anchor's selector, name, quote and snippet, a choice's
 * label and value). A returned message holds only the fields C2 names, so nothing else the page sent gets through.
 *
 * It takes the data only. The caller must first check that `event.source` is the open frame's `contentWindow`: this function can't.
 */
export function parseFrameMessage(data: unknown): FrameMessage | null {
  if (!isObject(data) || data.sl !== FRAME_MESSAGE_VERSION || typeof data.type !== 'string') {
    return null;
  }
  let json: string | undefined;
  try {
    json = JSON.stringify(data);
  } catch {
    return null;
  }
  if (json === undefined || encoder.encode(json).length > FRAME_MESSAGE_MAX_BYTES) return null;
  return parseFields(data.type, data);
}
