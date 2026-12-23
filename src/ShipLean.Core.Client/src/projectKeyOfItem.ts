// The project a work item belongs to, from its key: everything before the last "-" ("SHIP-189" is in "SHIP").
export function projectKeyOfItem(itemKey: string): string {
  return itemKey.slice(0, itemKey.lastIndexOf('-'));
}
