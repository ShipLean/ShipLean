export function TabCount({ count, testId }: { count: number; testId: string }) {
  if (count === 0) return null;
  return (
    <span
      data-testid={testId}
      className="inline-grid h-[17px] min-w-[17px] place-items-center rounded-full bg-sunken px-[5px] text-[10px] leading-none font-bold text-ink"
    >
      {count}
    </span>
  );
}
