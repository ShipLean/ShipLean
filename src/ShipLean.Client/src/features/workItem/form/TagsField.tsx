import { useId, useState } from 'react';
import { Chip } from '../../../components/Chip';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';
import { FieldCell } from './FieldCell';

// Above 900px "+ Add tag" is a dashed pill (work-item.html .tag-in); at touch the plain input it has always been.
const inputClass =
  'h-5 w-24 rounded-full border border-dashed border-edge bg-transparent px-2 text-[length:var(--text-xs)] text-ink placeholder:text-ink-muted focus-visible:border-solid focus-visible:outline-2 focus-visible:outline-signal';
const touchInputClass =
  'h-7 w-24 touch:h-8 touch:w-32 bg-transparent px-1 text-[length:var(--text-sm)] text-ink placeholder:text-ink-muted focus-visible:outline-2 focus-visible:outline-signal';

export function TagsField({
  value,
  changed,
  onChange,
}: {
  value: string[];
  changed: boolean;
  onChange: (tags: string[]) => void;
}) {
  const { touch } = useTouchShell();
  const inputId = useId();
  const [text, setText] = useState('');
  const add = () => {
    const tag = text.trim();
    setText('');
    if (tag !== '' && !value.includes(tag)) onChange([...value, tag]);
  };
  return (
    <FieldCell
      label="Tags"
      field="tags"
      changed={changed}
      htmlFor={inputId}
      className="grow touch:col-span-2"
    >
      <div
        data-testid={ids.tags}
        className="flex min-h-7 flex-wrap items-center gap-1 touch:gap-1.5 touch:gap-y-3 touch:[&>span]:h-7 touch:[&>span]:text-[length:var(--text-sm)]"
      >
        {value.map((tag) => (
          <Chip key={tag} onRemove={() => onChange(value.filter((t) => t !== tag))}>
            {tag}
          </Chip>
        ))}
        <input
          id={inputId}
          data-testid={ids.tagInput}
          placeholder="+ Add tag"
          autoComplete="off"
          className={touch ? touchInputClass : inputClass}
          value={text}
          onChange={(event) => setText(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === 'Enter') {
              event.preventDefault();
              add();
            }
          }}
          onBlur={add}
        />
      </div>
    </FieldCell>
  );
}
