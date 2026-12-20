// The Rituals item's calendar with a clock (the mock-up's glyph), sized to sit with the text glyphs of the other side menu icons.
export function RitualsIcon() {
  return (
    <svg
      viewBox="0 0 16 16"
      width="14"
      height="14"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.4"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      className="inline-block align-[-2px]"
    >
      <path d="M13.5 7V4.5a1.5 1.5 0 0 0-1.5-1.5H4a1.5 1.5 0 0 0-1.5 1.5V12A1.5 1.5 0 0 0 4 13.5h3.5" />
      <path d="M5 1.5V4.5M11 1.5V4.5M2.5 6.5h11" />
      <circle cx="11.5" cy="11.5" r="2.5" />
      <path d="M11.5 10.3v1.3l.9.5" />
    </svg>
  );
}
