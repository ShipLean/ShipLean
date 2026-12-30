import type { PromptLayerKind } from '@shiplean/core/api/prompts';

// The mock-up's numbering: the prompt itself is 2 and its agent sections 2a, so the layers after them are 3 and +.
// A prompt's files take 3 when it has them, which moves ways of working to 4.
const numbers: Record<PromptLayerKind, string> = {
  serverInstructions: '1',
  prompt: '2',
  agentSections: '2a',
  files: '3',
  waysOfWorking: '3',
  clientNotes: '+',
};

export function layerNumber(kind: PromptLayerKind, hasFiles: boolean): string {
  return kind === 'waysOfWorking' && hasFiles ? '4' : numbers[kind];
}

// The layers a custom version replaces.
export function isOwnedLayer(kind: PromptLayerKind): boolean {
  return kind === 'prompt' || kind === 'agentSections' || kind === 'files';
}
