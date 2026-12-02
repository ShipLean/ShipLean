export const MaxShots = 12;

export function shoot(count: number): number {
  if (count > MaxShots) {
    throw new Error("Too many shots");
  }
  return count;
}
