// The design-to-review mark: the prototype's outline speech bubble. It takes its colour from the text around it.
export function DesignMarkIcon({ className = 'size-3.5' }: { className?: string }) {
  return (
    <svg
      aria-hidden="true"
      viewBox="0 0 16 16"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.4"
      strokeLinejoin="round"
      className={`inline-block shrink-0 align-[-0.125em] ${className}`}
    >
      <path d="M2.5 3.5h11v7.5H8l-3 2.5V11H2.5z" />
    </svg>
  );
}
