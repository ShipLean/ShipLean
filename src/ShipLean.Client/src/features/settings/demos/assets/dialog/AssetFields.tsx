import { useId, type ReactNode, type RefObject } from 'react';
import { DEMO_ASSET_KINDS, type DemoAssetKind } from '@shiplean/core/api/demos';
import { demosTestIds as ids } from '../../../../demos/testIds';

export type AssetField = 'name' | 'kind' | 'whenToUse' | 'source' | 'file';

export interface AssetFieldRefs {
  name: RefObject<HTMLInputElement | null>;
  kind: RefObject<HTMLSelectElement | null>;
  whenToUse: RefObject<HTMLTextAreaElement | null>;
  source: RefObject<HTMLInputElement | null>;
}

export interface AssetFieldValues {
  name: string;
  kind: DemoAssetKind;
  whenToUse: string;
  source: string;
}

const KIND_LABELS: Record<DemoAssetKind, string> = {
  music: 'Music',
  voice: 'Voice',
  logo: 'Logo',
  image: 'Image',
  font: 'Font',
  clip: 'Clip',
  other: 'Other',
};

// The limits of the server's form (C3).
export const NAME_LIMIT = 120;
export const WHEN_LIMIT = 500;
export const SOURCE_LIMIT = 300;

const label = 'mb-1 block text-[length:var(--text-xs)] font-semibold text-ink';
const hint = 'm-0 mt-1 text-[length:var(--text-xs)] leading-normal text-ink-muted';
const control = 'field w-full touch:min-h-[var(--touch-target)]';

function Optional() {
  return <span className="font-normal text-ink-muted"> (optional)</span>;
}

function FieldError({
  id,
  testId,
  children,
}: {
  id: string;
  testId: string;
  children: ReactNode | null;
}) {
  return children === null ? null : (
    <p
      id={id}
      data-testid={testId}
      role="alert"
      className="m-0 mt-1 text-[length:var(--text-xs)] text-alert"
    >
      {children}
    </p>
  );
}

/** The four fields. `refusal` is the server's sentence for one of them; it shows under that field. */
export function AssetFields({
  values,
  locked,
  refusal,
  refs,
  onChange,
}: {
  values: AssetFieldValues;
  locked: boolean;
  refusal: { field: AssetField | null; message: string } | null;
  refs: AssetFieldRefs;
  onChange: (patch: Partial<AssetFieldValues>) => void;
}) {
  const base = useId();
  const under = (field: AssetField) => (refusal?.field === field ? refusal.message : null);
  const errorId = (field: AssetField) => `${base}-${field}-error`;
  const invalid = (field: AssetField) => (under(field) === null ? undefined : true);
  const described = (field: AssetField) => (under(field) === null ? undefined : errorId(field));

  return (
    <>
      <div className="grid grid-cols-[minmax(0,1fr)_130px] gap-3 touch:grid-cols-1">
        <div className="min-w-0">
          <label className={label} htmlFor={`${base}-name`}>
            Name
          </label>
          <input
            id={`${base}-name`}
            ref={refs.name}
            data-testid={ids.demoAssetName}
            className={control}
            value={values.name}
            maxLength={NAME_LIMIT}
            disabled={locked}
            aria-invalid={invalid('name')}
            aria-describedby={described('name')}
            onChange={(event) => onChange({ name: event.target.value })}
          />
          <FieldError id={errorId('name')} testId={ids.demoAssetNameError}>
            {under('name')}
          </FieldError>
        </div>
        <div className="min-w-0">
          <label className={label} htmlFor={`${base}-kind`}>
            Kind
          </label>
          <select
            id={`${base}-kind`}
            ref={refs.kind}
            data-testid={ids.demoAssetKind}
            className={control}
            value={values.kind}
            disabled={locked}
            aria-invalid={invalid('kind')}
            aria-describedby={described('kind')}
            onChange={(event) => onChange({ kind: event.target.value as DemoAssetKind })}
          >
            {DEMO_ASSET_KINDS.map((kind) => (
              <option key={kind} value={kind}>
                {KIND_LABELS[kind]}
              </option>
            ))}
          </select>
          <FieldError id={errorId('kind')} testId={ids.demoAssetError}>
            {under('kind')}
          </FieldError>
        </div>
      </div>
      <div className="min-w-0">
        <label className={label} htmlFor={`${base}-when`}>
          When to use it
          <Optional />
        </label>
        <textarea
          id={`${base}-when`}
          ref={refs.whenToUse}
          data-testid={ids.demoAssetWhen}
          className={`${control} h-auto py-1.5`}
          rows={3}
          value={values.whenToUse}
          maxLength={WHEN_LIMIT}
          disabled={locked}
          aria-invalid={invalid('whenToUse')}
          aria-describedby={[`${base}-when-hint`, described('whenToUse')]
            .filter((part) => part !== undefined)
            .join(' ')}
          onChange={(event) => onChange({ whenToUse: event.target.value })}
        />
        <FieldError id={errorId('whenToUse')} testId={ids.demoAssetError}>
          {under('whenToUse')}
        </FieldError>
        <p id={`${base}-when-hint`} className={hint}>
          Agents choose by this note. Say what it suits, what it doesn’t, and the moments that
          matter, such as where a drop lands.
        </p>
      </div>
      <div className="min-w-0">
        <label className={label} htmlFor={`${base}-source`}>
          Source and licence
          <Optional />
        </label>
        <input
          id={`${base}-source`}
          ref={refs.source}
          data-testid={ids.demoAssetSource}
          className={control}
          value={values.source}
          maxLength={SOURCE_LIMIT}
          disabled={locked}
          aria-invalid={invalid('source')}
          aria-describedby={[`${base}-source-hint`, described('source')]
            .filter((part) => part !== undefined)
            .join(' ')}
          onChange={(event) => onChange({ source: event.target.value })}
        />
        <FieldError id={errorId('source')} testId={ids.demoAssetError}>
          {under('source')}
        </FieldError>
        <p id={`${base}-source-hint`} className={hint}>
          Where it came from and what it may be used for. Worth filling in for music, because videos
          can go on YouTube.
        </p>
      </div>
    </>
  );
}
