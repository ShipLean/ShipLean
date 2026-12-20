import { useEffect, useRef, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { ApiRequestError } from '@shiplean/core/api/client';
import type {
  DemoAssetDto,
  DemoAssetForm,
  DemoAssetsDto,
  UploadOptions,
} from '@shiplean/core/api/demos';
import { showToast } from '../../../../../components/toastStore';
import {
  demoSettingsKey,
  useAddDemoAsset,
  useEditDemoAsset,
  useRemoveDemoAsset,
  useRestoreDemoAsset,
} from '../../../../demos/demosApi';
import { guessAsset, isAudio, isMp3 } from '../assetGuess';
import type { AssetField, AssetFieldValues, RegisterField } from './AssetFields';
import { tooLargeText, uploadStart, uploadStep, type UploadProgress } from './uploadText';

export type Phase = 'idle' | 'sending' | 'saving';

interface Refusal {
  field: AssetField | null;
  message: string;
}

const FIELDS: readonly string[] = ['name', 'kind', 'whenToUse', 'source', 'file'];
const asField = (field: string | undefined): AssetField | null =>
  field !== undefined && FIELDS.includes(field) ? (field as AssetField) : null;

/** Everything the Add and Edit dialog does: its fields, the file, saving with progress, refusals, Remove and Undo. */
export function useAssetDialog({
  projectId,
  assets,
  asset,
  onClose,
}: {
  projectId: string;
  assets: DemoAssetsDto;
  asset: DemoAssetDto | null;
  onClose: () => void;
}) {
  const queryClient = useQueryClient();
  const add = useAddDemoAsset(projectId);
  const edit = useEditDemoAsset(projectId);
  const remove = useRemoveDemoAsset(projectId);
  const restore = useRestoreDemoAsset(projectId);

  // The asset this dialog opened on. The list can change while it is open; the dialog never moves to another asset.
  const [opened] = useState(asset);
  const live =
    opened === null ? null : (assets.assets.find((other) => other.id === opened.id) ?? opened);

  const [values, setValues] = useState<AssetFieldValues>({
    name: opened?.name ?? '',
    kind: opened?.kind ?? 'other',
    whenToUse: opened?.whenToUse ?? '',
    source: opened?.source ?? '',
  });
  const [file, setFile] = useState<File | null>(null);
  const [fileError, setFileError] = useState<string | null>(null);
  const [refusal, setRefusal] = useState<Refusal | null>(null);
  const [phase, setPhase] = useState<Phase>('idle');
  const [removing, setRemoving] = useState(false);
  const [progress, setProgress] = useState<UploadProgress | null>(null);
  const [focusRequest, setFocusRequest] = useState<{ field: AssetField } | null>(null);

  const touched = useRef({ name: false, kind: false });
  const controller = useRef<AbortController | null>(null);
  const sending = useRef(false);
  const mounted = useRef(false);
  const removingNow = useRef(false);
  const elements = useRef<Partial<Record<AssetField, HTMLElement | null>>>({});
  const register: RegisterField = (field) => (element) => {
    elements.current[field] = element;
  };

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
      controller.current?.abort();
    };
  }, []);

  // Focus goes to the refused field once the form is enabled again.
  useEffect(() => {
    if (focusRequest === null) return;
    elements.current[focusRequest.field]?.focus();
  }, [focusRequest]);

  const busy = phase !== 'idle' || removing;
  const canSave =
    !busy && values.name.trim() !== '' && (opened !== null || file !== null) && fileError === null;

  const change = (patch: Partial<AssetFieldValues>) => {
    if (patch.name !== undefined) touched.current.name = true;
    if (patch.kind !== undefined) touched.current.kind = true;
    setRefusal(null);
    setValues((current) => ({ ...current, ...patch }));
  };

  const pick = (chosen: File) => {
    // The file part is locked while anything is busy: a drop must not change what is being saved.
    if (busy) return;
    setFile(chosen);
    setRefusal(null);
    setFileError(
      chosen.size > assets.maxBytes
        ? tooLargeText(
            assets.maxBytes,
            isAudio(chosen.name, chosen.type) && !isMp3(chosen.name, chosen.type),
          )
        : null,
    );
    if (opened === null) {
      const guess = guessAsset(chosen.name, chosen.type);
      setValues((current) => ({
        ...current,
        name: touched.current.name ? current.name : guess.name,
        kind: touched.current.kind ? current.kind : guess.kind,
      }));
    }
  };

  const refuse = (next: Refusal) => {
    if (next.field === 'file') {
      setFileError(next.message);
      setFocusRequest({ field: 'file' });
      return;
    }
    setRefusal(next);
    if (next.field !== null) setFocusRequest({ field: next.field });
  };

  const fail = (error: unknown) => {
    if (error instanceof Error && error.name === 'AbortError') {
      // The Cancel button that had focus is gone: focus goes to the file input once it is back.
      setFocusRequest({ field: 'file' });
      return;
    }
    if (!(error instanceof ApiRequestError)) {
      refuse({ field: null, message: 'Something went wrong. Try again.' });
      return;
    }
    const body = error.body as { field?: string } | undefined;
    if (error.code === 'not_found' && opened !== null) {
      // Someone else removed it: say so, read the settings again and keep what was typed.
      void queryClient.invalidateQueries({ queryKey: demoSettingsKey(projectId) });
      refuse({ field: null, message: `${error.message} Someone else may have removed it.` });
      return;
    }
    refuse({ field: asField(body?.field), message: error.message });
  };

  const close = () => {
    controller.current?.abort();
    onClose();
  };

  const save = async () => {
    // A second click before the first answer must not send again.
    if (sending.current || !canSave) return;
    sending.current = true;
    const abort = new AbortController();
    controller.current = abort;
    const form: DemoAssetForm = {
      name: values.name.trim(),
      kind: values.kind,
      whenToUse: values.whenToUse.trim(),
      source: values.source.trim(),
      file: file ?? undefined,
    };
    const options: UploadOptions = { signal: abort.signal };
    setRefusal(null);
    if (file === null) {
      setPhase('saving');
    } else {
      const start = uploadStart(file.size);
      setProgress(start.progress);
      setPhase(start.saving ? 'saving' : 'sending');
      options.onProgress = (sent, total) => {
        if (!mounted.current) return;
        const step = uploadStep(sent, total, file.size);
        setProgress(step.progress);
        if (step.saving) setPhase('saving');
      };
    }
    try {
      await (opened === null
        ? add.mutateAsync({ form, options })
        : edit.mutateAsync({ assetId: opened.id, form, options }));
      if (mounted.current) onClose();
    } catch (error) {
      if (mounted.current) fail(error);
    } finally {
      sending.current = false;
      controller.current = null;
      if (mounted.current) {
        setPhase('idle');
        setProgress(null);
      }
    }
  };

  // The dialog closes on Remove, so the toast and its Undo don't depend on this component being mounted: they use
  // the promise, never the callbacks of `mutate`, and the toast store.
  const removeAsset = async () => {
    // Like save: a second click in the same task must not send again.
    if (opened === null || busy || removingNow.current) return;
    removingNow.current = true;
    const name = live?.name ?? opened.name;
    setRemoving(true);
    setRefusal(null);
    try {
      await remove.mutateAsync(opened.id);
    } catch (error) {
      removingNow.current = false;
      if (mounted.current) {
        setRemoving(false);
        fail(error);
      }
      return;
    }
    let undone = false;
    showToast(`Removed ${name}`, {
      action: {
        label: 'Undo',
        onClick: () => {
          if (undone) return;
          undone = true;
          restore.mutateAsync(opened.id).catch((error: unknown) => {
            showToast(error instanceof Error ? error.message : 'That could not be restored.', {
              tone: 'danger',
            });
          });
        },
      },
    });
    if (mounted.current) onClose();
  };

  return {
    opened,
    live,
    values,
    file,
    fileError,
    refusal,
    phase,
    progress,
    busy,
    canSave,
    register,
    change,
    pick,
    save,
    close,
    cancelUpload: () => controller.current?.abort(),
    removeAsset,
  };
}
