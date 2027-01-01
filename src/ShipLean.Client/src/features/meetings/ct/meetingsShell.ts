import type { MemberDto } from '@shiplean/core/api/projects';
import {
  SHELL_MEMBERS,
  SHELL_PROJECT,
  type ShellOverrides,
} from '../../../pages/screenshots/shellStub';

// The project the way the real pages see it: Meetings turned on, so the side menu has its Meetings item (active on the
// two Meetings pages). The attendees of the meeting fixtures (Joel Dickson and Priya Shah, by their fixture ids) are
// members with an identity colour, so their avatars draw in colour as they do in the app.
const member = (id: string, name: string, initials: string, avatarColour: string): MemberDto => ({
  user: { id, name, initials, avatarColour, photoUrl: null },
  email: `${initials.toLowerCase()}@larkspur.dev`,
  role: 'member',
  status: 'active',
});

export const fixtureAttendeeMembers = [
  member('0199f000-0000-7000-8000-000000000001', 'Joel Dickson', 'JD', '#2f7fd8'),
  member('00000001-0000-4000-8000-000000000002', 'Priya Shah', 'PS', '#7b4fc9'),
];

export const meetingsOnShell: ShellOverrides = {
  projects: [
    {
      id: SHELL_PROJECT.id,
      key: SHELL_PROJECT.key,
      name: SHELL_PROJECT.name,
      role: SHELL_PROJECT.role,
      memberCount: SHELL_PROJECT.memberCount,
      isOnlyAdmin: false,
      meetingsEnabled: true,
      sprintsEnabled: true,
      designEnabled: false,
      designReviewEnabled: false,
      ritualsEnabled: false,
      findingsEnabled: false,
    },
  ],
  members: [...SHELL_MEMBERS, ...fixtureAttendeeMembers],
};
