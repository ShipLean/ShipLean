// The small round play mark before a video's name in an attachment list.
export function PlayMarker() {
  return (
    <span
      aria-hidden="true"
      className="mr-1.5 inline-grid size-4 flex-none place-items-center rounded-full bg-signal-soft align-middle text-[8px] text-signal"
    >
      ▶
    </span>
  );
}
