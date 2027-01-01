import { useQueryClient } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { ApiRequestError } from '@shiplean/core/api/client';
import type { ProjectSettingsDto } from '@shiplean/core/api/projects';
import { projectsKey } from '../../../queries/shared';
import { projectSettingsKey, saveProjectSettings, sprintsToCloseKey } from '../settingsApi';
import {
  changesBetween,
  parse,
  rebase,
  sameSettings,
  toDraft,
  toPut,
  validate,
  type FieldError,
  type SettingsDraft,
} from './model';

function isRefusalOf(body: unknown, field: string): boolean {
  return typeof body === 'object' && body !== null && (body as { field?: unknown }).field === field;
}

export type SaveResult = { ok: true } | { ok: false; errors: FieldError[] };

// The one draft of every tab: edited in place, applied by one save, put back by discard. A newer saved document (a
// teammate's save) replaces the draft while it is untouched; otherwise it becomes the base and the user's own edits
// are replayed on top (theirs are kept), and `stale` says so.
export function useSettingsDraft(projectId: string, settings: ProjectSettingsDto) {
  const queryClient = useQueryClient();
  const [base, setBase] = useState(() => toDraft(settings));
  const [draft, setDraft] = useState(base);
  const [seen, setSeen] = useState(settings);
  const [stale, setStale] = useState(false);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string>();
  const [showErrors, setShowErrors] = useState(false);

  const changes = changesBetween(base, draft, seen.states);
  if (settings !== seen) {
    setSeen(settings);
    if (changes.length === 0) {
      const next = toDraft(settings);
      setBase(next);
      setDraft(next);
    } else {
      const rebased = rebase(settings, base, draft, seen.states);
      setBase(rebased.base);
      setDraft(rebased.draft);
      const kept = changesBetween(rebased.base, rebased.draft, settings.states).length > 0;
      if (!kept) {
        // None of my edits are left over (they made the same ones, or a save whose answer was lost went through):
        // nothing was kept, and there is nothing to save again.
        setStale(false);
        setSaveError(undefined);
      } else if (!sameSettings(settings, seen)) setStale(true);
    }
  }

  // The server refuses the Rituals switch without a live agent connection, and an app name another project uses, with a
  // `validation` error on that field: it is shown at the field, with the errors Save finds itself.
  const [serverErrors, setServerErrors] = useState<FieldError[]>([]);
  // The draft a refused app name was sent from. The refusal is about that switch and that name, so it goes when either
  // changes: otherwise unticking the box would leave an error with no field to fix it in.
  const [refusedName, setRefusedName] = useState<SettingsDraft>();
  if (
    refusedName !== undefined &&
    (refusedName.findingsEnabled !== draft.findingsEnabled ||
      refusedName.findingsAppName !== draft.findingsAppName)
  ) {
    setRefusedName(undefined);
    setServerErrors([]);
  }
  const errors = [...(showErrors ? validate(draft, settings.states) : []), ...serverErrors];
  // The unit a save would switch to, which is asked about first. A draft Save would refuse shows its errors instead.
  const unitSwitch =
    base.estimateUnit !== draft.estimateUnit && validate(draft, settings.states).length === 0
      ? draft.estimateUnit
      : undefined;
  // A switch takes seconds, and a second Save in that time (the shortcut, a double press) must not send another.
  const inFlight = useRef(false);

  const discard = () => {
    setDraft(base);
    setShowErrors(false);
    setSaveError(undefined);
    setServerErrors([]);
    setStale(false);
  };

  // Resolves with the errors to jump to, or ok. A refusal from the server is `saveError`, shown as its own message.
  const save = async (): Promise<SaveResult> => {
    if (inFlight.current) return { ok: false, errors: [] };
    setSaveError(undefined);
    setServerErrors([]);
    setRefusedName(undefined);
    const result = parse(draft, settings.states);
    setShowErrors(true);
    if ('errors' in result) return { ok: false, errors: result.errors };
    setSaving(true);
    inFlight.current = true;
    try {
      const put = toPut(draft, result.parsed, base.estimateUnit);
      const saved = await saveProjectSettings(projectId, put);
      const next = toDraft(saved);
      setBase(next);
      setDraft(next);
      setSeen(saved);
      setStale(false);
      setShowErrors(false);
      queryClient.setQueryData(projectSettingsKey(projectId), saved);
      // This tab drops its own event: everything read from the project, and the project list, reads itself again.
      await queryClient.invalidateQueries({ queryKey: projectsKey });
      return { ok: true };
    } catch (failure) {
      if (!(failure instanceof ApiRequestError)) {
        // No answer: the server may have saved, and this tab ignores its own event. Not awaited, offline it waits.
        setSaveError(
          'The connection was lost, so the settings may or may not have been saved. Check them before you save again.',
        );
        void queryClient.invalidateQueries({ queryKey: projectsKey });
        return { ok: false, errors: [] };
      }
      // A sprint started since the box was unticked: the page reads again which ones to close.
      if (isRefusalOf(failure.body, 'sprintsEnabled')) {
        void queryClient.invalidateQueries({ queryKey: sprintsToCloseKey(projectId) });
      }
      if (failure.code === 'validation' && isRefusalOf(failure.body, 'ritualsEnabled')) {
        const refused: FieldError[] = [
          { tab: 'rituals', field: 'ritualsEnabled', message: failure.message },
        ];
        setServerErrors(refused);
        return { ok: false, errors: refused };
      }
      if (failure.code === 'validation' && isRefusalOf(failure.body, 'findingsAppName')) {
        const refused: FieldError[] = [
          { tab: 'general', field: 'findingsAppName', message: failure.message },
        ];
        setServerErrors(refused);
        setRefusedName(draft);
        return { ok: false, errors: refused };
      }
      setSaveError(failure.message);
      return { ok: false, errors: [] };
    } finally {
      inFlight.current = false;
      setSaving(false);
    }
  };

  return {
    draft,
    setDraft,
    changes,
    errors,
    unitSwitch,
    stale,
    saving,
    saveError,
    save,
    discard,
  };
}
