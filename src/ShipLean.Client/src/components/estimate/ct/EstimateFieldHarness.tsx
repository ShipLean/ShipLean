import { useState } from 'react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import { EstimateField } from '../EstimateField';
import { fieldHarnessIds } from './harnessIds';

/** Holds the draft as an item's page does, and shows what onChange last gave. */
export function EstimateFieldHarness({
  tokens,
  type = 'story',
  childNoun = 'tasks',
}: {
  tokens: TokenEstimateDto;
  type?: WorkItemTypeId;
  childNoun?: 'stories' | 'tasks' | 'items';
}) {
  const [value, setValue] = useState(tokens.own);
  const [sent, setSent] = useState('nothing');
  return (
    <div>
      <EstimateField
        tokens={tokens}
        type={type}
        childNoun={childNoun}
        value={value}
        changed={value !== tokens.own}
        onChange={(next) => {
          setSent(String(next));
          if (next !== undefined) setValue(next);
        }}
      />
      <output data-testid={fieldHarnessIds.sent}>{sent}</output>
      <button
        type="button"
        data-testid={fieldHarnessIds.discard}
        onClick={() => setValue(tokens.own)}
      >
        Discard
      </button>
    </div>
  );
}
