import { designTestIds } from '../testIds';

// The chosen HTML page in its sandbox. Without allow-same-origin the page can't reach the app (D32).
export function MockupFrameView({ baseUrl, name }: { baseUrl: string; name: string }) {
  return (
    <div className="grid min-h-0 flex-1 bg-sunken p-3 touch:p-0">
      <iframe
        sandbox="allow-scripts"
        title={name}
        data-testid={designTestIds.mockupFrame}
        src={baseUrl + encodeURIComponent(name)}
        className="size-full min-h-[70vh] rounded-[var(--radius-md)] border border-edge bg-white touch:rounded-none touch:border-0"
      />
    </div>
  );
}
