// The small round play mark before a video's name in an attachment list. The row sets the space after it, by its gap or a class.
export function PlayMarker({ className = '' }: { className?: string }) {
  return (
    <span
      aria-hidden="true"
      className={`inline-grid size-4 flex-none place-items-center rounded-full bg-signal-soft align-middle text-[8px] text-signal ${className}`}
    >
      ▶
    </span>
  );
}
