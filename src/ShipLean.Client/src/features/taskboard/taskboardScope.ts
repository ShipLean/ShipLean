/** What a Taskboard grid is scoped to: one sprint (the Taskboard), one Feature (the Feature board) or a project's work with no Feature (the No Feature board). */
export type TaskboardScope =
  | { kind: 'sprint'; sprintId: string }
  | { kind: 'feature'; featureId: string }
  | { kind: 'noFeature'; projectId: string };

/** The id of the sprint, Feature or (with no Feature) project, for keys. */
export const scopeId = (scope: TaskboardScope): string => {
  switch (scope.kind) {
    case 'sprint':
      return scope.sprintId;
    case 'feature':
      return scope.featureId;
    case 'noFeature':
      return scope.projectId;
  }
};
