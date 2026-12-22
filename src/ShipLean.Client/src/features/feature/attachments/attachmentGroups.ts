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

export type ListedGroup = {
  kind: AttachmentKind | 'mockup' | 'design';
  title: string;
  hint: string;
  attachments: AttachmentDto[];
};

// Marked files lead in their own groups. A page marked both as a screen mock-up and as a design is listed once,
// under Designs to review. With both switches off, the groups are exactly the kinds.
export function listedGroups(
  list: AttachmentDto[],
  designOn: boolean,
  reviewOn: boolean,
): ListedGroup[] {
  const marked = designOn
    ? ofMockups(list).filter((attachment) => !(reviewOn && attachment.design))
    : [];
  const designs = reviewOn ? ofDesigns(list) : [];
  return [
    ...(marked.length === 0
      ? []
      : [
          {
            kind: 'mockup' as const,
            title: mockupGroup.title,
            hint: mockupGroup.hint(marked.length),
            attachments: marked,
          },
        ]),
    ...(designs.length === 0
      ? []
      : [
          {
            kind: 'design' as const,
            title: designGroup.title,
            hint: designGroup.hint(designs.length),
            attachments: designs,
          },
        ]),
    ...attachmentGroups.map(({ kind, title, hint }) => ({
      kind,
      title,
      hint,
      attachments: (designOn ? ofKindUnmarked(list, kind) : ofKind(list, kind)).filter(
        (attachment) => !(reviewOn && attachment.design),
      ),
    })),
  ].filter((group) => group.attachments.length > 0);
}
