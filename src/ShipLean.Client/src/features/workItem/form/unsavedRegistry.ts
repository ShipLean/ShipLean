export type GuardScope = 'page' | 'modal';

// The work item forms that have unsaved changes, by form and scope. The one UnsavedGuardHost reads it when a navigation
// starts. SprintScreensOnly also subscribes, to redirect once the forms are clean.
const dirtyForms = new Map<string, GuardScope>();
const listeners = new Set<() => void>();

export function setFormDirty(id: string, scope: GuardScope, dirty: boolean) {
  if (dirty) dirtyForms.set(id, scope);
  else dirtyForms.delete(id);
  listeners.forEach((listener) => listener());
}

export function subscribeDirtyForms(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

export function hasDirtyForm(scope: GuardScope): boolean {
  return [...dirtyForms.values()].includes(scope);
}
