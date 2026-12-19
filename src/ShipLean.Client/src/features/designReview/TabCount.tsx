export function TabCount({
  count,
  testId,
  tone = 'plain',
}: {
  count: number;
  testId: string;
  tone?: 'warn' | 'plain';
}) {
  if (count === 0) return null;
  return (
    <span
      data-testid={testId}
      data-tone={tone}
      className={`inline-grid h-[17px] min-w-[17px] place-items-center rounded-full px-[5px] text-[10px] leading-none font-bold ${tone === 'warn' ? 'bg-[var(--color-warn)] text-panel' : 'bg-sunken text-ink'}`}
    >
      {count}
    </span>
  );
}
