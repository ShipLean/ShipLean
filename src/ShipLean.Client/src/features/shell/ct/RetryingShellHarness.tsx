import { useState } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ShellHarness } from './ShellHarness';

// The shell under a client that retries failed reads, as the app's does: the component-test client never retries, so a
// read that has to give up at once can only be seen here.
export function RetryingShellHarness() {
  const [client] = useState(
    () => new QueryClient({ defaultOptions: { queries: { retry: 3, retryDelay: 0 } } }),
  );
  return (
    <QueryClientProvider client={client}>
      <ShellHarness />
    </QueryClientProvider>
  );
}
