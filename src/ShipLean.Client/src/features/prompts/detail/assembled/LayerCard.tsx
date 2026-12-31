import type { PromptDto, PromptLayerDto, PromptStatus } from '@shiplean/core/api/prompts';
import { promptsTestIds as ids } from '../../testIds';
import { Chip, type ChipTone } from '../../../../components/Chip';
import { isOwnedLayer, layerNumber } from './layerNumber';

// The dot matches the detail header's status chip: purple for a custom in use, amber for a built-in that changed.
const statusLabels: Record<
  PromptStatus,
  { tone: ChipTone; label: (p: PromptDto) => string; dot: string | null }
> = {
  builtIn: { tone: 'muted', label: () => 'Built-in', dot: null },
  custom: { tone: 'purple', label: (p) => `Custom v${p.custom?.number}`, dot: 'bg-label-purple' },
  builtInUpdated: { tone: 'warn', label: () => 'Built-in updated', dot: 'bg-caution' },
  usingBuiltIn: { tone: 'muted', label: () => 'Using built-in', dot: null },
};

// Planned layers say Planned, the layers this prompt owns carry its status chip, the rest are Fixed.
function chipOf(layer: PromptLayerDto, prompt: PromptDto, owned: boolean) {
  const status = statusLabels[prompt.status];
  return (
    <span data-testid={ids.assembledLayerChip} className="inline-flex">
      {layer.planned ? (
        <Chip>Planned</Chip>
      ) : owned ? (
        <Chip tone={status.tone}>
          {status.dot === null ? null : (
            <span
              aria-hidden="true"
              data-testid={ids.assembledLayerChipDot}
              className={`size-1.5 rounded-full ${status.dot}`}
            />
          )}
          {status.label(prompt)}
        </Chip>
      ) : (
        <Chip>Fixed</Chip>
      )}
    </span>
  );
}

// One layer of what the agent gets: a numbered circle, title, one-line note and a chip.
export function LayerCard(props: { layer: PromptLayerDto; prompt: PromptDto; hasFiles: boolean }) {
  const { layer, prompt, hasFiles } = props;
  const owned = !layer.planned && isOwnedLayer(layer.kind);
  const testId = layer.planned
    ? ids.assembledLayerPlanned
    : layer.kind === 'prompt'
      ? ids.assembledLayerThis
      : layer.kind === 'files'
        ? ids.assembledFiles
        : ids.assembledLayer;
  const border = layer.planned
    ? 'border-dashed border-edge'
    : owned
      ? 'border-signal shadow-[inset_0_0_0_1px_var(--color-signal)]'
      : 'border-edge';
  return (
    <li
      data-testid={testId}
      data-kind={layer.kind}
      data-owned={owned}
      className={`grid grid-cols-[26px_minmax(0,1fr)_auto] items-center gap-2 rounded-control border bg-panel px-2.5 py-2 text-[length:var(--text-sm)] ${border}`}
    >
      <span
        data-testid={ids.assembledLayerNumber}
        aria-hidden="true"
        className={`grid size-[22px] place-items-center rounded-full text-[length:var(--text-2xs)] font-bold ${
          owned ? 'bg-signal text-signal-ink' : 'bg-sunken text-ink-muted'
        }`}
      >
        {layerNumber(layer.kind, hasFiles)}
      </span>
      <span className="grid min-w-0">
        <strong>{layer.title}</strong>
        {layer.note === null ? null : (
          <span className="text-[length:var(--text-xs)] text-ink-muted">{layer.note}</span>
        )}
      </span>
      {chipOf(layer, prompt, owned)}
    </li>
  );
}
