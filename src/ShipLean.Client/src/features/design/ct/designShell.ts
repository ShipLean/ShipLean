import {
  SHELL_MEMBERS,
  SHELL_PROJECT,
  type ShellOverrides,
} from '../../../pages/screenshots/shellStub';

// The project the way the real pages see it: Design turned on, so the side menu has its Design item (active on the two
// Design pages).
export const designOnShell: ShellOverrides = {
  projects: [
    {
      id: SHELL_PROJECT.id,
      key: SHELL_PROJECT.key,
      name: SHELL_PROJECT.name,
      role: SHELL_PROJECT.role,
      memberCount: SHELL_PROJECT.memberCount,
      isOnlyAdmin: false,
      meetingsEnabled: false,
      sprintsEnabled: true,
      designEnabled: true,
      designReviewEnabled: false,
      ritualsEnabled: false,
      findingsEnabled: false,
    },
  ],
  members: SHELL_MEMBERS,
};
