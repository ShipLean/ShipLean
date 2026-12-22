import { useRef, useState, type DragEvent, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { checkUploads } from '../featureApi';
import { featureTestIds as ids } from '../testIds';
import { useTouchShell } from '../../../touch/useTouchShell';
import { isHtmlPage } from '@shiplean/core/api/attachments';
import { canMarkAsMockup } from '@shiplean/core/api/mockupFiles';
import { useDesignOn } from '../mockups/useDesignOn';
import { useDesignReviewOn } from '../mockups/useDesignReviewOn';
import { uploadAttachment } from '../../workItem/side/attachmentUpload';
import { workItemAttachmentsKey } from '../../workItem/workItemApi';
import { DropZoneContext, type ChooseOptions } from './dropZoneContext';
import { DropOverlay, isUploadable, type DropEntry } from './DropOverlay';

const carriesFiles = (event: DragEvent) => event.dataTransfer.types.includes('Files');

// Files dropped anywhere on the form (or chosen on the hidden drop input) are checked first; the overlay shows each
// file's outcome, and Upload sends the ones the check allows. Attachments save at once and never touch the draft.
export function FeatureDropZone({
  item,
  children,
}: Pick<FeatureRegionProps, 'item'> & { children: ReactNode }) {
  const queryClient = useQueryClient();
  const { touch } = useTouchShell();
  const [entries, setEntries] = useState<DropEntry[] | null>(null);
  const [dragging, setDragging] = useState(false);
  const [uploading, setUploading] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  const [checkError, setCheckError] = useState<string | null>(null);
  const designOn = useDesignOn(item.projectId);
  // The tick's state, and whether the chooser that is open asked for it to start on.
  const [checked, setChecked] = useState(false);
  const wantsMark = useRef(false);
  const reviewOn = useDesignReviewOn({ id: item.projectId });
  const [designChecked, setDesignChecked] = useState(false);
  const wantsDesign = useRef(false);
  const isPage = (file: File) => isHtmlPage(file.name, file.type);
  // Screen mock-ups and designs to review exist only on a Feature. The same drop zone must not offer them elsewhere.
  const featureLevel = item.type.id === 'feature';
  const designOffered =
    featureLevel && reviewOn && (entries?.some((entry) => isPage(entry.file)) ?? false);
  const markable = (file: File) => canMarkAsMockup(file.name, file.type);
  const offered =
    featureLevel && designOn && (entries?.some((entry) => markable(entry.file)) ?? false);

  const offer = async (files: File[]) => {
    if (files.length === 0) return;
    setCheckError(null);
    try {
      const checked = await checkUploads(item.id, {
        files: files.map((file) => ({
          name: file.name,
          sizeBytes: file.size,
          contentType: file.type,
        })),
      });
      setChecked(wantsMark.current);
      wantsMark.current = false;
      setDesignChecked(
        wantsDesign.current ||
          files.some((file, index) => isPage(file) && checked.files[index]?.design === true),
      );
      wantsDesign.current = false;
      setEntries(
        files.map((file, index) => ({
          file,
          outcome: checked.files[index]?.outcome ?? 'add',
          message: checked.files[index]?.message ?? '',
          design: checked.files[index]?.design ?? false,
          nextVersion: checked.files[index]?.nextVersion ?? null,
          error: null,
        })),
      );
    } catch (error) {
      setCheckError(error instanceof Error ? error.message : 'The files could not be checked.');
    }
  };

  const upload = async () => {
    if (!entries) return;
    setUploading(true);
    const after: DropEntry[] = [];
    for (const entry of entries) {
      if (!isUploadable(entry)) {
        after.push(entry);
        continue;
      }
      try {
        // A markable file carries the ticks when they are offered; every other file goes without the options.
        const options = {
          ...(offered && markable(entry.file) ? { screenMockup: checked } : {}),
          ...(designOffered && isPage(entry.file) ? { design: designChecked } : {}),
        };
        await uploadAttachment(
          item.id,
          entry.file,
          Object.keys(options).length === 0 ? undefined : options,
        );
      } catch (error) {
        after.push({
          ...entry,
          error: error instanceof Error ? error.message : 'The upload failed.',
        });
      }
    }
    setUploading(false);
    await queryClient.invalidateQueries({
      queryKey: workItemAttachmentsKey(item.projectId, item.key),
    });
    // Nothing is left to fix when every allowed file went up and the rest were only refused by the check.
    setEntries(after.some((entry) => entry.error) ? after.filter((entry) => entry.error) : null);
  };

  return (
    <div
      data-testid={ids.dropZone}
      className={
        !touch && dragging ? 'outline-2 -outline-offset-2 outline-signal outline-dashed' : undefined
      }
      onDragOver={(event) => {
        if (!carriesFiles(event)) return;
        event.preventDefault();
        setDragging(true);
      }}
      onDragLeave={(event) => {
        if (event.currentTarget === event.target) setDragging(false);
      }}
      onDrop={(event) => {
        if (!carriesFiles(event)) return;
        event.preventDefault();
        setDragging(false);
        void offer(Array.from(event.dataTransfer.files));
      }}
    >
      <input
        ref={input}
        data-testid={ids.dropInput}
        type="file"
        multiple
        aria-label="Drop files to attach"
        className="hidden"
        onChange={(event) => {
          const files = Array.from(event.target.files ?? []);
          event.target.value = '';
          void offer(files);
        }}
      />
      {checkError ? (
        <p
          role="alert"
          data-testid={ids.dropError}
          className="m-0 text-[length:var(--text-sm)] text-alert"
        >
          {checkError}
        </p>
      ) : null}
      <DropZoneContext
        value={(options?: ChooseOptions) => {
          wantsMark.current = options?.screenMockup === true;
          wantsDesign.current = options?.design === true;
          input.current?.click();
        }}
      >
        {children}
      </DropZoneContext>
      {entries ? (
        <DropOverlay
          itemKey={item.key}
          entries={entries}
          uploading={uploading}
          onUpload={() => void upload()}
          mockups={{ offered, checked, onChange: setChecked }}
          designs={{ offered: designOffered, checked: designChecked, onChange: setDesignChecked }}
          onCancel={() => setEntries(null)}
        />
      ) : null}
    </div>
  );
}
