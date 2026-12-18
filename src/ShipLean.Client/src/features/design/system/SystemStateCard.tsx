import { Link } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { DesignSystemDto } from '@shiplean/core/api/design';
import { routePath } from '../../../routes';
import { copyDesignText } from '../copyDesignText';
import { designTestIds } from '../testIds';
import { designStandardUrl } from './designStandardUrl';
import { ReadAgainButton } from './ReadAgainButton';

// What a page shows when there is no system to draw: one centred card, by the answer's status.
export function SystemStateCard({
  project,
  design,
}: {
  project: ProjectDto;
  design: DesignSystemDto;
}) {
  const repo = design.source?.repo ?? '';
  const manifest = design.source?.manifestPath ?? 'design/design-system.json';
  const branch = design.source?.branch ?? 'main';
  return (
    <section
      data-testid={designTestIds.stateCard}
      data-status={design.status}
      className="mx-auto my-14 grid w-full max-w-[620px] justify-items-start gap-3 rounded-lg border border-edge bg-panel p-5 touch:my-4 touch:w-auto"
    >
      {design.status === 'noManifest' || design.status === 'broken' ? (
        <>
          <h1 data-testid={designTestIds.stateTitle} className="m-0 text-lg font-semibold">
            {design.status === 'broken'
              ? 'The design system file can’t be read'
              : 'No design system found yet'}
          </h1>
          {design.status === 'broken' && design.problem !== null ? (
            <p className="m-0 text-sm text-ink-muted">
              <code className="font-mono">{manifest}</code>
              {` on ${branch} at ${design.problem.sha} ${design.problem.message}`}
            </p>
          ) : null}
          <p className="m-0 text-sm text-ink-muted">
            {'ShipLean looks for '}
            <code className="font-mono">{manifest}</code>
            {` on ${branch}. That file says where the tokens, logo, components and current screens are. Without it, agents have to search the repo and guess.`}
          </p>
          <p className="m-0 text-sm text-ink-muted">
            Give this prompt to an agent that has the repo open:
          </p>
          <pre
            data-testid={designTestIds.setupPrompt}
            className="m-0 w-full whitespace-pre-wrap rounded-md border border-edge bg-canvas px-3 py-2.5 font-mono text-[length:var(--text-xs)] leading-[1.6]"
          >
            {design.setupPrompt}
          </pre>
          <div className="flex flex-wrap items-center gap-2.5">
            <button
              type="button"
              className="btn-signal touch:min-h-(--touch-target)"
              data-testid={designTestIds.copyPrompt}
              onClick={() => void copyDesignText(design.setupPrompt ?? '')}
            >
              Copy prompt
            </button>
            <a
              className="btn-plain"
              data-testid={designTestIds.readStandard}
              href={designStandardUrl}
              target="_blank"
              rel="noreferrer"
            >
              Read the standard
            </a>
          </div>
        </>
      ) : null}
      {design.status === 'noRepository' ? (
        <>
          <h1 data-testid={designTestIds.stateTitle} className="m-0 text-lg font-semibold">
            No repository set
          </h1>
          <p className="m-0 text-sm text-ink-muted">
            ShipLean reads the design system from the project’s repository. A project admin sets it
            in Settings.
          </p>
          <Link
            className="btn"
            data-testid={designTestIds.openSettings}
            to={routePath('projectSettings', { key: project.key, tab: 'general' })}
          >
            Open Settings
          </Link>
        </>
      ) : null}
      {design.status === 'notRead' ? (
        <>
          <h1 data-testid={designTestIds.stateTitle} className="m-0 text-lg font-semibold">
            Not read yet
          </h1>
          <p className="m-0 text-sm text-ink-muted">ShipLean hasn’t read this repository yet.</p>
          <ReadAgainButton projectId={project.id} label="Read now" testId={designTestIds.readNow} />
        </>
      ) : null}
      {design.status === 'unreadable' ? (
        <>
          <h1 data-testid={designTestIds.stateTitle} className="m-0 text-lg font-semibold">
            Can’t reach the repository
          </h1>
          <p className="m-0 text-sm text-ink-muted">
            {`ShipLean can’t read ${repo}. Check that it exists and that the instance’s GitHub or GitLab token can read it.`}
          </p>
          <ReadAgainButton projectId={project.id} />
        </>
      ) : null}
    </section>
  );
}
