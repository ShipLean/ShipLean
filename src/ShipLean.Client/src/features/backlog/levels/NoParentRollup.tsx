import type { BacklogRowDto } from '@shiplean/core/api/views';
import { EstimateMark } from '../../../components/estimate/EstimateMark';

// What the No parent group says on its right: its Features count, and in a token project the sum the server sent for it.
export function NoParentRollup({ row, features }: { row: BacklogRowDto; features: number }) {
  return (
    <>
      {features} {features === 1 ? 'Feature' : 'Features'}
      {row.tokens != null ? (
        <>
          {' · '}
          <EstimateMark tokens={row.tokens} type="feature" />
        </>
      ) : null}
    </>
  );
}
