// Files on a work item. C#: ShipLean.Contracts.Attachments. Nothing is omitted: absent values are null; timestamps are
// ISO strings and labels are formatted by the server.
import type { YouTubeVisibility } from './demos';
import type { MockupFrameDto } from './design';
import type { MarkdownImageDto, MarkdownOutlineEntryDto } from './markdown';
import type { TypeRef, UserRef } from './refs';

export type AttachmentKind = 'markdown' | 'image' | 'video' | 'file';

export type AttachmentYouTubeState = 'pending' | 'published' | 'failed' | 'deleted';

/**
 * A video's trip to YouTube (publish_video). `url` and `privacy` are set once it is published (`privacy` is what YouTube reported back);
 * `failure` says why a send failed, and POST /api/attachments/{id}/youtube/retry sends it again. `warning`, on a published video, says what
 * YouTube didn't take (its thumbnail or the playlist); the video itself is up. `deletedLabel` says when the video was deleted
 * from YouTube and by whom; a deleted video has only its state and this label.
 */
export interface AttachmentYouTubeDto {
  state: AttachmentYouTubeState;
  url: string | null;
  privacy: YouTubeVisibility | null;
  failure: string | null;
  warning: string | null;
  deletedLabel: string | null;
}

export interface AttachmentDto {
  id: string;
  workItemId: string;
  name: string;
  contentType: string;
  sizeBytes: number;
  /** Null for an import with no user. */
  uploadedBy: UserRef | null;
  createdAt: string;
  createdLabel: string;
  /** "/api/attachments/{id}/content". */
  downloadUrl: string;
  /** From the name and content type: `.md` or text/markdown, png/jpeg/gif/webp/svg, video/mp4, video/webm or video/quicktime, else file. */
  kind: AttachmentKind;
  /** How many earlier files of the same name this one replaced. */
  replacedCount: number;
  /** Set when an agent attached it; `via` is then the MCP tool name. */
  agentName: string | null;
  via: string | null;
  /** Set only for a video sent with publish_video. */
  youTube: AttachmentYouTubeDto | null;
  /** A picture or HTML page on a Feature that is marked as a screen mock-up (Design › Mock-ups). */
  screenMockup: boolean;
  /** An HTML page on a Feature that is marked as a design to review; a page can be both a screen mock-up and a design. */
  design: boolean;
}

export type AttachmentOutcome = 'add' | 'replace' | 'tooLarge' | 'overTotal';

/** Body of POST /api/work-items/{id}/attachments/check. */
export interface AttachmentCheckRequest {
  files: { name: string; sizeBytes: number; contentType: string }[];
}

/** One outcome per requested file, in request order. `message` is '' when the outcome needs none. */
export interface AttachmentCheckDto {
  files: {
    name: string;
    outcome: AttachmentOutcome;
    message: string;
    design: boolean;
    nextVersion: number | null;
  }[];
}

/** GET /api/attachments/{id}/markdown. `siblings` are the item's other Markdown files. */
export interface AttachmentMarkdownDto {
  attachment: AttachmentDto;
  workItem: { id: string; key: string; title: string; type: TypeRef };
  markdown: string;
  html: string;
  outline: MarkdownOutlineEntryDto[];
  images: MarkdownImageDto[];
  siblings: AttachmentDto[];
}

/**
 * POST /api/attachments/{id}/frame. An HTML page renders in the Design viewer's sandboxed frame: `frame.baseUrl` plus the
 * file's name, whose sibling files load by name from there.
 */
export interface AttachmentFrameDto {
  attachment: AttachmentDto;
  workItem: { id: string; key: string; title: string; type: TypeRef };
  frame: MockupFrameDto;
}

/** GET /api/attachments/{id}/video. `otherVideos` are the same item's other live videos, oldest first, without this one. */
export interface AttachmentVideoDto {
  attachment: AttachmentDto;
  workItem: { id: string; key: string; title: string; type: TypeRef };
  otherVideos: AttachmentDto[];
}

/** Mirrors C#'s AttachmentKinds.IsHtmlPage: an `.html` or `.htm` name, or a text/html type. */
export function isHtmlPage(name: string, contentType: string): boolean {
  const lower = name.toLowerCase();
  const mediaType = (contentType.split(';')[0] ?? '').trim().toLowerCase();
  return lower.endsWith('.html') || lower.endsWith('.htm') || mediaType === 'text/html';
}
