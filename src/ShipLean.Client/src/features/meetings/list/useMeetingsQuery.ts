import { useSearchParams } from 'react-router-dom';
import { paramsOf, queryOf, type MeetingsQuery } from './meetingsQuery';

// The list's filters, kept in the address so a view can be shared and Back works. A change keeps the other parameters.
export function useMeetingsQuery() {
  const [params, setParams] = useSearchParams();
  const change = (patch: Partial<MeetingsQuery>) =>
    setParams((current) => paramsOf({ ...queryOf(current), ...patch }, current), { replace: true });
  return {
    query: queryOf(params),
    change,
    clear: () =>
      change({
        words: undefined,
        from: undefined,
        to: undefined,
        attendee: undefined,
        unlinked: undefined,
      }),
  };
}
