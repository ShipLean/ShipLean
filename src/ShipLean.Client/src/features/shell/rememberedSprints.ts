// The last sprints setting this browser saw for each project, so that a project without sprints doesn't show the Sprints
// menu while the project list loads. Only a hint: the list wins when it arrives.
const keyOf = (projectKey: string) => `shiplean.sprints.${projectKey}`;

// Undefined when nothing usable is stored, or storage is blocked.
export function readRememberedSprints(projectKey: string): boolean | undefined {
  try {
    const stored = localStorage.getItem(keyOf(projectKey));
    return stored === 'on' ? true : stored === 'off' ? false : undefined;
  } catch {
    return undefined;
  }
}

export function rememberSprints(projectKey: string, enabled: boolean): void {
  try {
    localStorage.setItem(keyOf(projectKey), enabled ? 'on' : 'off');
  } catch {
    // Storage is blocked or full: the next load waits for the list.
  }
}
