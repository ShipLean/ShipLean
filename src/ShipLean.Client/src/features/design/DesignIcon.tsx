// The Design menu icon from the mock-up: a square, a circle, a triangle and a solid square, drawn with the text colour.
export function DesignIcon() {
  return (
    <svg
      viewBox="0 0 16 16"
      width="14"
      height="14"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.4"
      strokeLinejoin="round"
      aria-hidden="true"
      className="inline-block align-[-2px]"
    >
      <rect x="2.2" y="2.2" width="5" height="5" rx="1" />
      <circle cx="11.3" cy="4.7" r="2.5" />
      <path d="M4.7 9 7.2 13.6H2.2z" />
      <rect x="8.8" y="8.8" width="5" height="5" rx="1" fill="currentColor" />
    </svg>
  );
}
