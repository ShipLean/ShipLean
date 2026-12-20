// A multipart upload that reports its progress and can be cancelled. fetch reports neither, so this is XMLHttpRequest
// (React Native has it too). It behaves like sendForm: the same headers and credentials, error body, lost session and
// 413 message.
import { platform } from '../platform';
import {
  ApiRequestError,
  errorFromText,
  formHeaders,
  orTooLarge,
  parseBody,
  reportLostSession,
} from './client';

export interface UploadOptions {
  onProgress?: (sentBytes: number, totalBytes: number) => void;
  signal?: AbortSignal;
}

const cancelled = () =>
  Object.assign(new Error('The upload was cancelled.'), { name: 'AbortError' });

export function sendFormWithProgress<T>(
  method: string,
  path: string,
  form: FormData,
  tooLarge: string,
  options: UploadOptions = {},
): Promise<T> {
  const { onProgress, signal } = options;
  return new Promise<T>((resolve, reject) => {
    if (signal?.aborted) {
      reject(cancelled());
      return;
    }
    const host = platform();
    const xhr = new XMLHttpRequest();
    xhr.open(method, host.apiOrigin() + path);
    for (const [name, value] of Object.entries(formHeaders())) xhr.setRequestHeader(name, value);
    xhr.withCredentials = host.credentials() !== 'omit';
    const cancel = () => xhr.abort();
    const finish = () => signal?.removeEventListener('abort', cancel);
    signal?.addEventListener('abort', cancel);
    if (onProgress !== undefined) {
      xhr.upload.onprogress = (event) => {
        if (event.lengthComputable) onProgress(event.loaded, event.total);
      };
    }
    xhr.onload = () => {
      finish();
      if (xhr.status >= 200 && xhr.status < 300) {
        try {
          resolve(parseBody<T>(xhr.status, xhr.responseText));
        } catch (error) {
          reject(error);
        }
        return;
      }
      const error = reportLostSession(errorFromText(xhr.status, xhr.responseText), false);
      reject(orTooLarge(error, tooLarge));
    };
    xhr.onerror = () => {
      finish();
      reject(new ApiRequestError('The upload failed. Check your connection.', 0, 'internal_error'));
    };
    xhr.onabort = () => {
      finish();
      reject(cancelled());
    };
    xhr.send(form);
  });
}
