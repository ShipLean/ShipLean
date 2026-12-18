import { showToast } from '../../components/toastStore';

// Copies a text to the clipboard and says so. Both Design pages copy prompts, fixes and tokens this way.
export async function copyDesignText(text: string, message = 'Copied'): Promise<void> {
  await navigator.clipboard.writeText(text);
  showToast(message);
}
