import { useState } from 'react';
import { ApiRequestError } from '@shiplean/core/api/client';
import { LINK_TYPES, type LinkType } from '@shiplean/core/api/persisted';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import { inputClass } from '../form/inputClasses';
import { linkSignature, newDraftLink, type DraftLink } from '../form/draft';
import { workItemTestIds as ids } from '../testIds';
import { getMeeting } from '@shiplean/core/api/meetings';
import { fetchWorkItem } from '../workItemApi';
import { isWebUrl, linkTypeLabels, MEETING_TYPE } from './linkTypes';

const buttonClass =
  'inline-flex h-7 touch:h-[var(--touch-target)] items-center rounded-control border px-3 text-[length:var(--text-sm)] font-medium focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-signal disabled:opacity-50';

// Adds a link, or edits `initial`: a type, then a work item or meeting key of this project or a web address. A work item is looked
// up by key when the form is submitted, so the link carries the item's id.
export function LinkForm({
  itemType,
  presetType,
  projectId,
  itemKey,
  others,
  initial,
  onSubmit,
  onCancel,
}: {
  /** The item the link is on. Caused by is offered on a Bug only. */
  itemType?: WorkItemTypeId;
  /** The type the form opens with, for a new link. */
  presetType?: LinkType;
  projectId: string;
  itemKey: string;
  others: readonly DraftLink[];
  initial: DraftLink | null;
  onSubmit: (link: DraftLink) => void;
  onCancel: () => void;
}) {
  const [type, setType] = useState<LinkType>(initial?.type ?? presetType ?? 'related');
  const [key, setKey] = useState(initial?.key ?? '');
  const [url, setUrl] = useState(initial?.url ?? '');
  const [title, setTitle] = useState(initial?.title ?? '');
  const [error, setError] = useState<string | null>(null);
  const [checking, setChecking] = useState(false);

  const finish = (value: Omit<DraftLink, 'uid' | 'id'>) => {
    if (others.some((other) => linkSignature(other) === linkSignature(value))) {
      setError('That link is already on this work item.');
      return;
    }
    // Submitting what the link already is changes nothing.
    onSubmit(
      initial && linkSignature(initial) === linkSignature(value) ? initial : newDraftLink(value),
    );
  };

  const submit = async () => {
    setError(null);
    if (type === 'url') {
      const address = url.trim();
      if (!isWebUrl(address)) {
        setError('Enter a full URL starting with https://');
        return;
      }
      finish({
        type,
        workItemId: null,
        key: null,
        url: address,
        title: title.trim() || null,
        card: null,
        autoLinked: null,
      });
      return;
    }
    const wanted = key.trim().toUpperCase();
    if (wanted === '') {
      setError('Enter the key of a work item in this project.');
      return;
    }
    if (wanted === itemKey) {
      setError("A work item can't link to itself.");
      return;
    }
    setChecking(true);
    try {
      const target = await fetchWorkItem(projectId, wanted);
      if (type === 'causedBy' && target.type.id !== 'task') {
        setError('Caused by links to the Task that introduced the bug.');
        return;
      }
      // A meeting is hidden from search, so it is picked by its key; its start shows on the row.
      let found: Awaited<ReturnType<typeof getMeeting>> | null = null;
      if (target.type.id === MEETING_TYPE) {
        try {
          found = await getMeeting(target.key);
        } catch (failure) {
          setError(
            failure instanceof ApiRequestError && failure.status === 404
              ? `${wanted} isn't a meeting in this project.`
              : (failure as Error).message,
          );
          return;
        }
      }
      const meeting = found
        ? {
            startedAt: found.startedAt,
            startedAtLabel: found.startedAtLabel,
            summary: found.summary,
          }
        : null;
      finish({
        type,
        workItemId: target.id,
        key: target.key,
        url: null,
        title: target.title,
        card: null,
        autoLinked: null,
        meeting,
      });
    } catch (failure) {
      setError(
        failure instanceof ApiRequestError && failure.status === 404
          ? `${wanted} isn't a work item in this project.`
          : (failure as Error).message,
      );
    } finally {
      setChecking(false);
    }
  };

  return (
    <form
      data-testid={ids.linkForm}
      className="grid touch:grid-cols-[minmax(0,1fr)] gap-1.5 rounded-panel border border-signal bg-panel p-2"
      onSubmit={(event) => {
        event.preventDefault();
        void submit();
      }}
    >
      <select
        data-testid={ids.linkType}
        aria-label="Link type"
        className={`${inputClass} touch:h-[var(--touch-target)]`}
        value={type}
        onChange={(event) => {
          setType(event.target.value as LinkType);
          setError(null);
        }}
      >
        {LINK_TYPES.filter((option) => option !== 'causedBy' || itemType === 'bug').map(
          (option) => (
            <option key={option} value={option}>
              {linkTypeLabels[option]}
            </option>
          ),
        )}
      </select>
      {type === 'url' ? (
        <>
          <input
            data-testid={ids.linkUrl}
            aria-label="URL"
            placeholder="https://"
            autoComplete="off"
            className={`${inputClass} touch:h-[var(--touch-target)]`}
            value={url}
            onChange={(event) => setUrl(event.target.value)}
          />
          <input
            data-testid={ids.linkTitle}
            aria-label="Link title"
            placeholder="Title (optional)"
            autoComplete="off"
            className={`${inputClass} touch:h-[var(--touch-target)]`}
            value={title}
            onChange={(event) => setTitle(event.target.value)}
          />
        </>
      ) : (
        <input
          data-testid={ids.linkKey}
          aria-label="Work item key"
          placeholder="Work item key, such as SHIP-120"
          autoComplete="off"
          className={`${inputClass} touch:h-[var(--touch-target)]`}
          value={key}
          onChange={(event) => setKey(event.target.value)}
        />
      )}
      {error ? (
        <span
          data-testid={ids.linkError}
          role="alert"
          className="text-[length:var(--text-xs)] text-alert"
        >
          {error}
        </span>
      ) : null}
      <div className="flex touch:flex-wrap items-center gap-2">
        <button
          type="submit"
          data-testid={ids.linkSubmit}
          disabled={checking}
          className={`${buttonClass} border-signal bg-signal text-signal-ink`}
        >
          {initial ? 'Update link' : 'Add link'}
        </button>
        <button
          type="button"
          data-testid={ids.linkCancel}
          className={`${buttonClass} border-edge bg-panel text-ink hover:bg-signal-soft`}
          onClick={onCancel}
        >
          Cancel
        </button>
        <span className="ml-auto text-[length:var(--text-xs)] text-ink-muted">
          Saved with the form
        </span>
      </div>
    </form>
  );
}
