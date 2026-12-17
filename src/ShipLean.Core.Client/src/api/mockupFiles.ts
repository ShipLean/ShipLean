const imageExtensions = ['.png', '.jpg', '.jpeg', '.gif', '.webp', '.svg'];
const imageTypes = ['image/png', 'image/jpeg', 'image/gif', 'image/webp', 'image/svg+xml'];

const extensionOf = (name: string) => {
  const dot = name.lastIndexOf('.');
  return dot < 0 ? '' : name.slice(dot).toLowerCase();
};

/**
 * Mirrors C#'s MockupFiles.CanMark (which uses AttachmentKinds.Of): a picture or an HTML page can be a screen mock-up.
 * Markdown by name or type is never a picture, whatever else it claims to be.
 */
export function canMarkAsMockup(name: string, contentType: string): boolean {
  const extension = extensionOf(name);
  const mediaType = (contentType.split(';')[0] ?? '').trim().toLowerCase();
  const markdown = extension === '.md' || mediaType === 'text/markdown';
  const picture =
    !markdown && (imageExtensions.includes(extension) || imageTypes.includes(mediaType));
  return picture || extension === '.html' || extension === '.htm' || mediaType === 'text/html';
}
