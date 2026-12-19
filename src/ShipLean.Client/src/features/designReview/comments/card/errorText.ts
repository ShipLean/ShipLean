import { ApiRequestError } from '@shiplean/core/api/client';

// What a refused write says inline (E2's field names: anchor.selector, anchor.name, anchor.quote, anchor.snippet, anchor.textStart, body).
// The server's own words are shown as text; an error with no field gets a plain line.
export function writeErrorText(error: unknown, plain: string): string {
  if (!(error instanceof ApiRequestError)) return plain;
  const field = (error.body as { field?: string } | undefined)?.field;
  if (field === 'body') return error.message;
  if (field !== undefined && field.startsWith('anchor.')) {
    return `This part of the design can't take a comment. ${error.message}`;
  }
  return plain;
}
