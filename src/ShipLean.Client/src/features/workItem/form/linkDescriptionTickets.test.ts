import { expect, test } from 'vitest';
import { linkDescriptionTickets } from './linkDescriptionTickets';

const html = [
  '<p>Follow SHIP-172, ship-173 and SHIP-141. PAY-9 stays put.</p>',
  '<p><code>SHIP-174</code></p>',
  '<pre>SHIP-175</pre>',
  '<p><a href="https://example.com/ship">SHIP-176</a></p>',
].join('');

function linked(source: string, itemKey = 'SHIP-141') {
  return new DOMParser().parseFromString(
    linkDescriptionTickets(source, 'SHIP', itemKey),
    'text/html',
  );
}

test('linkDescriptionTickets_WhenSameProjectKey_ShouldLinkItAndKeepTheWrittenText', () => {
  const document = linked(html);
  const upper = document.querySelector('a[data-item-key="SHIP-172"]');
  const lower = document.querySelector('a[data-item-key="SHIP-173"]');

  expect(upper?.getAttribute('href')).toBe('/p/SHIP/items/SHIP-172');
  expect(upper?.textContent).toBe('SHIP-172');
  expect(lower?.getAttribute('href')).toBe('/p/SHIP/items/SHIP-173');
  expect(lower?.textContent).toBe('ship-173');
  expect(document.querySelectorAll('a[data-item-key]')).toHaveLength(2);
});

test('linkDescriptionTickets_WhenOwnKeyCodeOrExistingLink_ShouldLeaveThoseAsText', () => {
  const document = linked(html);

  expect(document.querySelector('a[data-item-key="SHIP-141"]')).toBeNull();
  expect(document.body.textContent).toContain('PAY-9');
  expect(document.querySelector('a[data-item-key="PAY-9"]')).toBeNull();
  expect(document.querySelector('code')?.textContent).toBe('SHIP-174');
  expect(document.querySelector('code a')).toBeNull();
  expect(document.querySelector('pre a')).toBeNull();
  expect(document.querySelector('a[href="https://example.com/ship"]')?.textContent).toBe(
    'SHIP-176',
  );
});

test('linkDescriptionTickets_WhenNoKey_ShouldReturnTheSameHtml', () => {
  const source = '<p>Let <strong>returning</strong> customers pay.</p>';

  expect(linkDescriptionTickets(source, 'SHIP', 'SHIP-141')).toBe(source);
});

test('linkDescriptionTickets_WhenKeyIsAnotherProject_ShouldLeaveIt', () => {
  const source = '<p>See SHIP-172</p>';

  expect(linkDescriptionTickets(source, 'XTZ', 'XTZ-1')).toBe(source);
});
