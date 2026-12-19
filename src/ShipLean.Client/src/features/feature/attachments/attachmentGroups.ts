import type { AttachmentDto, AttachmentKind } from '@shiplean/core/api/attachments';

export const attachmentGroups: { kind: AttachmentKind; title: string; hint: string }[] = [
  { kind: 'markdown', title: 'Markdown', hint: 'opens rendered' },
  { kind: 'video', title: 'Videos', hint: 'plays here' },
  { kind: 'image', title: 'Images', hint: 'preview' },
  { kind: 'file', title: 'Files', hint: 'download' },
];

/** The limits the server enforces by default; the note under the rail and the drop overlay quote them. */
export const limitsNote = 'Up to 25 MB a file and 250 MB a Feature.';

/** The group Design adds: marked files leave their kind group and are listed here, first. */
export const mockupGroup = { title: 'Screen mock-ups', hint: (count: number) => `${count} files` };

/** The group design review adds, after the screen mock-ups. */
export const designGroup = {
  title: 'Designs to review',
  hint: (count: number) => `${count} ${count === 1 ? 'page' : 'pages'}`,
};

export const ofDesigns = (list: AttachmentDto[]) => list.filter((attachment) => attachment.design);

export const ofMockups = (list: AttachmentDto[]) =>
  list.filter((attachment) => attachment.screenMockup);

export const ofKind = (list: AttachmentDto[], kind: AttachmentKind) =>
  list.filter((attachment) => attachment.kind === kind);

/** With Design on, a kind group holds only the files that are not marked. */
export const ofKindUnmarked = (list: AttachmentDto[], kind: AttachmentKind) =>
  ofKind(list, kind).filter((attachment) => !attachment.screenMockup);
