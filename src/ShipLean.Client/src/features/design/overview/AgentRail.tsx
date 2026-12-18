import { Link } from 'react-router-dom';
import type { DesignSourceDto, DesignSystemDetailDto } from '@shiplean/core/api/design';
import { routePath } from '../../../routes';
import { copyDesignText } from '../copyDesignText';
import { designTestIds } from '../testIds';

const overline =
  'text-[length:var(--text-xs)] font-semibold tracking-wider text-ink-muted uppercase';
const hint = 'm-0 text-[length:var(--text-sm)] text-ink-muted';
const code = 'font-mono text-[length:var(--text-xs)]';
const pre =
  'm-0 whitespace-pre-wrap rounded-[5px] border border-edge bg-panel px-2.5 py-2 font-mono text-[length:var(--text-xs)] leading-[1.55]';
const link = 'text-signal underline';

// The right-hand column (after the content at touch widths): what agents get, the mock-ups tool, a prompt to try, and the source.
export function AgentRail({
  projectKey,
  system,
  source,
}: {
  projectKey: string;
  system: DesignSystemDetailDto;
  source: DesignSourceDto;
}) {
  const shortName = source.repo.split('/').pop() ?? source.repo;
  const width = Math.max(...system.agentFiles.map((file) => file.label.length)) + 2;
  return (
    <aside
      aria-label="For agents"
      className="grid content-start gap-5 [overflow-wrap:anywhere] border-l border-edge p-4 touch:border-t touch:border-l-0 touch:p-3"
    >
      <section className="grid gap-2">
        <span className={overline}>For agents</span>
        <p className={hint}>
          {'An agent working in '}
          <span className={code}>{shortName}</span>
          {' has these files already. '}
          <code className={code}>design_system</code>
          {' tells it where they are:'}
        </p>
        <pre data-testid={designTestIds.agentFiles} className={`${pre} break-all`}>
          {system.agentFiles.map((file) => `${file.label.padEnd(width)}${file.path}`).join('\n')}
        </pre>
        <p className={hint}>An agent working anywhere else gets the contents.</p>
      </section>
      <section className="grid gap-2">
        <span className={overline}>Mock-ups</span>
        <p className={hint}>
          <code className={code}>design_mockups</code>
          {' lists the screen mock-ups on a Feature, with a download link for each.'}
        </p>
      </section>
      <section className="grid justify-items-start gap-2">
        <span className={overline}>Try it</span>
        <pre data-testid={designTestIds.tryPrompt} className={`${pre} w-full`}>
          {system.tryPrompt}
        </pre>
        <button
          type="button"
          className="btn !h-[22px] !px-[7px] text-[length:var(--text-xs)] touch:!h-auto"
          data-testid={designTestIds.copyTryPrompt}
          onClick={() => void copyDesignText(system.tryPrompt, 'Prompt copied')}
        >
          Copy prompt
        </button>
      </section>
      <section className="grid gap-2">
        <span className={overline}>Source</span>
        <dl
          data-testid={designTestIds.sourceLinks}
          className="m-0 grid grid-cols-[78px_minmax(0,1fr)] gap-x-2 gap-y-1 text-[length:var(--text-sm)]"
        >
          <dt className="text-ink-muted">Repository</dt>
          <dd className="m-0 [overflow-wrap:anywhere]">
            <a className={link} href={source.repoUrl} target="_blank" rel="noreferrer">
              {source.repo}
            </a>
          </dd>
          <dt className="text-ink-muted">Manifest</dt>
          <dd className="m-0 [overflow-wrap:anywhere]">
            <a className={link} href={source.manifestUrl} target="_blank" rel="noreferrer">
              {source.manifestPath}
            </a>
          </dd>
          {source.sha === null ? null : (
            <>
              <dt className="text-ink-muted">Commit</dt>
              <dd className="m-0">
                {source.commitUrl === null ? (
                  <code className={code}>{source.sha}</code>
                ) : (
                  <a
                    className={`${link} ${code}`}
                    href={source.commitUrl}
                    target="_blank"
                    rel="noreferrer"
                  >
                    {source.sha}
                  </a>
                )}
                {source.committedLabel === null ? '' : ` · ${source.committedLabel}`}
              </dd>
            </>
          )}
          <dt className="text-ink-muted">Updates</dt>
          <dd className="m-0">Every 10 minutes</dd>
          <dt />
          <dd className="m-0">
            <Link
              className={link}
              to={routePath('projectSettings', { key: projectKey, tab: 'general' })}
            >
              Change in Settings
            </Link>
          </dd>
        </dl>
      </section>
    </aside>
  );
}
