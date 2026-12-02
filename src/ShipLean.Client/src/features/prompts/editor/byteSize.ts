const encoder = new TextEncoder();

/** The size the server measures (P11): UTF-8 bytes after `\r\n` becomes `\n`. */
export function promptByteSize(text: string): number {
  return encoder.encode(text.replaceAll('\r\n', '\n')).length;
}
