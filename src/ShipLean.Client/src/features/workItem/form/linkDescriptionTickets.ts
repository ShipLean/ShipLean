import { routePath } from '../../../routes';

const projectKeyPattern = /^[A-Za-z]{2,4}$/;

// Turns a same-project key written on its own (XTZ-123) in rendered description HTML into a link to that item.
// Code, an existing link and the open item's own key stay text. The characters on screen stay as they were written.
export function linkDescriptionTickets(html: string, projectKey: string, itemKey: string): string {
  if (html === '' || !projectKeyPattern.test(projectKey)) return html;
  const pattern = new RegExp(`\\b${projectKey}-(\\d+)\\b`, 'gi');
  pattern.lastIndex = 0;
  if (!pattern.test(html)) return html;

  const document = new DOMParser().parseFromString(`<div>${html}</div>`, 'text/html');
  const root = document.body.firstElementChild;
  if (!root) return html;

  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  const texts: Text[] = [];
  while (walker.nextNode()) {
    if (walker.currentNode instanceof Text) texts.push(walker.currentNode);
  }

  const canonicalProject = projectKey.toUpperCase();
  let linked = false;
  for (const node of texts) {
    if (skipped(node)) continue;
    pattern.lastIndex = 0;
    const matches = [...node.data.matchAll(pattern)];
    if (matches.length === 0) continue;
    const fragment = document.createDocumentFragment();
    let cursor = 0;
    for (const match of matches) {
      const index = match.index ?? 0;
      const written = match[0];
      const number = match[1];
      if (index > cursor) fragment.append(document.createTextNode(node.data.slice(cursor, index)));
      const key = number === undefined ? undefined : `${canonicalProject}-${number}`;
      if (key === undefined || key.toUpperCase() === itemKey.toUpperCase()) {
        fragment.append(document.createTextNode(written));
      } else {
        const anchor = document.createElement('a');
        anchor.setAttribute('href', routePath('workItem', { key: canonicalProject, itemKey: key }));
        anchor.setAttribute('data-item-key', key);
        anchor.textContent = written;
        fragment.append(anchor);
        linked = true;
      }
      cursor = index + written.length;
    }
    if (cursor < node.data.length) {
      fragment.append(document.createTextNode(node.data.slice(cursor)));
    }
    node.replaceWith(fragment);
  }
  return linked ? root.innerHTML : html;
}

function skipped(node: Text): boolean {
  for (let element = node.parentElement; element; element = element.parentElement) {
    if (element.tagName === 'A' || element.tagName === 'CODE' || element.tagName === 'PRE')
      return true;
  }
  return false;
}
