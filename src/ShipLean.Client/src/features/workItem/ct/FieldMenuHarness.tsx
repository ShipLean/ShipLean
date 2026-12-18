import { FieldMenu, type FieldMenuLook } from '../form/FieldMenu';

// One FieldMenu with a single item, pinned to the right of a 600px row, so a spec can check each look and alignment.
export function FieldMenuHarness({
  look,
  align,
}: {
  look: FieldMenuLook;
  align?: 'start' | 'end';
}) {
  return (
    <div style={{ display: 'flex', justifyContent: 'flex-end', width: 600, padding: 40 }}>
      <FieldMenu
        buttonTestId="field-menu-harness"
        buttonLabel="More"
        button={look === 'icon' ? '⋯' : 'Active'}
        look={look}
        align={align}
      >
        {() => <button type="button">One</button>}
      </FieldMenu>
    </div>
  );
}
