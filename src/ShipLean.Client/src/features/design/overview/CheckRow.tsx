import { useState } from 'react';
import { Link } from 'react-router-dom';
import type { DesignCheckDto } from '@shiplean/core/api/design';
import { routePath } from '../../../routes';
import { copyDesignText } from '../copyDesignText';
import { useAddDesignCheckStory } from '../designQueries';
import { designTestIds } from '../testIds';
import { CheckResult } from './CheckResult';

const small = 'btn !h-[22px] !px-[7px] text-[length:var(--text-xs)] touch:!h-auto';

// One check: number, name, result, what ShipLean found, and for a failing check the fix prompt and the backlog story.
export function CheckRow({
  check,
  projectId,
  projectKey,
}: {
  check: DesignCheckDto;
  projectId: string;
  projectKey: string;
}) {
  const add = useAddDesignCheckStory(projectId);
  const [added, setAdded] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);
  const storyKey = added ?? check.storyKey;
  const storyText = added === null ? `${check.storyKey} in the backlog` : `${added} added`;
  const onAdd = () => {
    setFailed(false);
    add.mutate(check.id, {
      onSuccess: (story) => setAdded(story.key),
      onError: () => setFailed(true),
    });
  };
  return (
    <div
      data-testid={designTestIds.checkRow}
      data-check={check.id}
      data-state={check.state}
      className="grid min-h-9 grid-cols-[44px_170px_110px_minmax(0,1fr)_auto] items-center gap-x-2 border-b border-edge px-3 py-[5px] text-[length:var(--text-sm)] last:border-b-0 touch:grid-cols-[40px_minmax(0,1fr)_auto] touch:gap-x-3 touch:py-2"
    >
      <span className="tabular-nums text-ink-muted">{check.id}</span>
      <span className="font-medium">{check.name}</span>
      <span className="whitespace-nowrap touch:col-start-3 touch:row-start-1">
        <CheckResult state={check.state} />
      </span>
      <span className="min-w-0 [overflow-wrap:anywhere] touch:col-span-2 touch:col-start-2 touch:pt-[3px] touch:text-ink-muted">
        {check.found}
      </span>
      {check.state === 'fail' ? (
        <span className="grid justify-items-end gap-1 touch:col-span-2 touch:col-start-2 touch:justify-items-start touch:pt-1.5">
          <span className="flex flex-wrap items-center gap-1.5">
            <button
              type="button"
              className={small}
              data-testid={designTestIds.copyFix}
              onClick={() => void copyDesignText(check.fixPrompt ?? '', 'Fix prompt copied')}
            >
              Copy fix prompt
            </button>
            {storyKey === null ? (
              <button
                type="button"
                className={small}
                data-testid={designTestIds.addToBacklog}
                disabled={add.isPending}
                onClick={onAdd}
              >
                {add.isPending ? 'Adding…' : 'Add to backlog'}
              </button>
            ) : (
              <Link
                data-testid={designTestIds.storyLink}
                className="text-signal underline"
                to={routePath('workItem', { key: projectKey, itemKey: storyKey })}
              >
                {storyText}
              </Link>
            )}
          </span>
          {failed ? (
            <span role="alert" className="text-[length:var(--text-xs)] text-alert">
              Could not add this to the backlog.
            </span>
          ) : null}
        </span>
      ) : null}
    </div>
  );
}
